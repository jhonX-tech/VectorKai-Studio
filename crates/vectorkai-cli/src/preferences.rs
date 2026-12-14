//! Memoria de ajustes del usuario. Un vecino cercano solo modifica el perfil
//! cuando la imagen, la escala y las medidas son compatibles.
use std::{
    fs,
    hash::{DefaultHasher, Hash, Hasher},
    path::Path,
};
use vectorkai_core::{
    auto::{self, Features},
    ColorImage, Config, FitMode, Layout, Preset,
};

pub fn name(p: Preset) -> &'static str {
    match p {
        Preset::Logo => "logo",
        Preset::Poster => "poster",
        Preset::Photo => "photo",
        Preset::PixelArt => "pixel",
        Preset::Binary => "binary",
    }
}

fn kind(s: &str) -> Option<Preset> {
    match s {
        "logo" => Some(Preset::Logo),
        "poster" => Some(Preset::Poster),
        "photo" => Some(Preset::Photo),
        "pixel" => Some(Preset::PixelArt),
        "binary" => Some(Preset::Binary),
        _ => None,
    }
}

pub fn settings(p: Preset, c: &Config) -> String {
    let layout = if c.layout == Layout::Mosaic {
        "mosaic"
    } else {
        "stacked"
    };
    let mode = match c.fit.mode {
        FitMode::Pixel => "pixel",
        FitMode::Polygon => "polygon",
        FitMode::Spline => "spline",
    };
    format!(
        "{} {layout} {mode} {} {} {} {} {} {} {} {} {}",
        name(p),
        usize::from(c.auto_palette),
        c.max_colors,
        c.color_threshold,
        c.filter_speckle,
        c.fit.epsilon,
        c.fit.smooth_iterations,
        c.svg.precision,
        c.levels,
        c.binary_threshold
    )
}

fn parse_settings(text: &str) -> Option<(Preset, Config)> {
    let mut it = text.split_ascii_whitespace();
    let preset = kind(it.next()?)?;
    let mut c = Config::from_preset(preset);
    c.layout = match it.next()? {
        "mosaic" => Layout::Mosaic,
        "stacked" => Layout::Stacked,
        _ => return None,
    };
    c.fit.mode = match it.next()? {
        "pixel" => FitMode::Pixel,
        "polygon" => FitMode::Polygon,
        "spline" => FitMode::Spline,
        _ => return None,
    };
    c.auto_palette = match it.next()? {
        "1" => true,
        "0" => false,
        _ => return None,
    };
    c.max_colors = it.next()?.parse().ok()?;
    c.color_threshold = it.next()?.parse().ok()?;
    c.filter_speckle = it.next()?.parse().ok()?;
    c.fit.epsilon = it.next()?.parse().ok()?;
    c.fit.smooth_iterations = it.next()?.parse().ok()?;
    c.svg.precision = it.next()?.parse().ok()?;
    c.levels = it.next()?.parse().ok()?;
    c.binary_threshold = it.next()?.parse().ok()?;
    if it.next().is_some()
        || c.max_colors > 64
        || (c.auto_palette && c.max_colors != 16)
        || !(0.005..=0.3).contains(&c.color_threshold)
        || c.filter_speckle > 64
        || !(0.0..=5.0).contains(&c.fit.epsilon)
        || c.fit.smooth_iterations > 4
        || c.svg.precision > 6
        || !(1..=6).contains(&c.levels)
    {
        return None;
    }
    Some((preset, c))
}

pub struct Sample {
    key: u64,
    width: u32,
    height: u32,
    base: Preset,
    features: Features,
}

impl Sample {
    pub fn new(img: &ColorImage, base: Preset, features: Features) -> Self {
        let mut h = DefaultHasher::new();
        (img.width, img.height, &img.pixels).hash(&mut h);
        Sample {
            key: h.finish(),
            width: img.width,
            height: img.height,
            base,
            features,
        }
    }

    pub fn record(&self, p: Preset, c: &Config) -> String {
        let values = self
            .features
            .iter()
            .map(|v| format!("{v:.6}"))
            .collect::<Vec<_>>()
            .join(" ");
        format!(
            "{:016x} {} {} {} {values} | {}",
            self.key,
            self.width,
            self.height,
            name(self.base),
            settings(p, c)
        )
    }

    fn candidate(&self, row: &str) -> Option<(f64, Preset, Config)> {
        let (descriptor, params) = row.split_once(" | ")?;
        let mut it = descriptor.split_ascii_whitespace();
        let key = u64::from_str_radix(it.next()?, 16).ok()?;
        let w = it.next()?.parse::<u32>().ok()?;
        let h = it.next()?.parse::<u32>().ok()?;
        let base = kind(it.next()?)?;
        let mut features = [0.; 11];
        for v in &mut features {
            *v = it.next()?.parse::<f64>().ok()?;
            if !(0.0..=1.0).contains(v) {
                return None;
            }
        }
        if it.next().is_some() || w == 0 || h == 0 {
            return None;
        }
        let (chosen, config) = parse_settings(params)?;
        if key == self.key && (w, h) == (self.width, self.height) {
            return Some((-1., chosen, config));
        }
        // Los cambios a blanco y negro o a píxel se limitan al original si
        // el clasificador no había recomendado ya ese tipo de imagen.
        if base != self.base
            || (chosen != base && matches!(chosen, Preset::Binary | Preset::PixelArt))
            || (chosen != base && matches!(base, Preset::Binary | Preset::PixelArt))
            || self.features[9] == 0.
            || features[9] == 0.
        {
            return None;
        }
        let sx = self.width as f64 / w as f64;
        let sy = self.height as f64 / h as f64;
        if !(0.67..=1.5).contains(&sx)
            || !(0.67..=1.5).contains(&sy)
            || !(0.83..=1.2).contains(&(sx / sy))
        {
            return None;
        }
        let d = auto::distance(&features, &self.features);
        (d <= 0.018).then_some((d, chosen, config))
    }

    pub fn nearest(&self, path: &Path) -> Option<(&'static str, Preset, Config)> {
        if fs::metadata(path).ok()?.len() > 256 * 1024 {
            return None;
        }
        let rows = fs::read_to_string(path).ok()?;
        let (distance, p, c) = rows
            .lines()
            .rev()
            .take(256)
            .filter_map(|row| self.candidate(row))
            .min_by(|a, b| a.0.total_cmp(&b.0))?;
        Some((if distance < 0. { "exact" } else { "similar" }, p, c))
    }
}
