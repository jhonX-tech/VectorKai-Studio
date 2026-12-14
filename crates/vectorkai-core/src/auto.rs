//! Perfil automático. El análisis de color y textura usa las mismas medidas
//! en el entrenamiento y en el ejecutable. El modelo está integrado en Rust.
use crate::{auto_model::PROTOTYPES, Color, ColorImage, Config, Preset};

/// Cobertura de los 8 y 32 tonos principales, frecuencias de contraste de
/// vecinos, proporción de tintas extremas, color, textura, variedad y degradado.
pub type Features = [f64; 11];

#[derive(Debug)]
pub struct Analysis {
    pub features: Features,
    visible: usize,
    dark: usize,
    light: usize,
    chromatic: usize,
    soft_alpha: usize,
    threshold: u8,
}

fn contrast(a: Color, b: Color) -> u8 {
    a.r.abs_diff(b.r)
        .max(a.g.abs_diff(b.g))
        .max(a.b.abs_diff(b.b))
}

/// Muestreo estratificado. Variar la posición dentro de cada franja evita
/// medir siempre la misma columna de una cuadrícula o un patrón periódico.
pub fn analyze(img: &ColorImage) -> Analysis {
    let count = img.pixels.len() / 4;
    let samples = count.min(32768);
    let mut bins = [0_u32; 4096];
    let (mut visible, mut dark, mut light, mut chromatic, mut soft_alpha) = (0, 0, 0, 0, 0);
    let (mut lo, mut hi) = (0_u64, 0_u64);
    let (mut pairs, mut equal, mut flat, mut mild, mut strong, mut textured) = (0, 0, 0, 0, 0, 0);
    let mut gradients = 0;
    let mut alpha_ramps = 0;
    let radius = (img.width.min(img.height) / 32).clamp(3, 24);
    let mut seed = 711_u32;
    let w = img.width as usize;
    for i in 0..samples {
        seed = seed.wrapping_mul(1664525).wrapping_add(1013904223);
        let start = (i as u64 * count as u64 / samples as u64) as usize;
        let end = ((i + 1) as u64 * count as u64 / samples as u64) as usize;
        let index = start + (seed as usize >> 8) % (end - start);
        let (x, y) = ((index % w) as u32, (index / w) as u32);
        let c = img.get_pixel(x, y);
        if c.a < 128 {
            // Una sombra suave puede ser completamente translúcida. Buscar
            // cambios graduales de alfa a ambos lados evita medir como sombra
            // el antialias de un único píxel junto a un borde opaco.
            if c.a >= 4
                && x >= radius
                && y >= radius
                && x < img.width.saturating_sub(radius)
                && y < img.height.saturating_sub(radius)
            {
                for (dx, dy) in [(radius, 0), (0, radius)] {
                    let a = img.get_pixel(x - dx, y - dy).a;
                    let b = img.get_pixel(x + dx, y + dy).a;
                    if a.min(b) > 0
                        && a.max(b) < 128
                        && a.abs_diff(b) >= 4
                        && a.midpoint(b).abs_diff(c.a) <= 3
                    {
                        alpha_ramps += 1;
                        break;
                    }
                }
            }
            continue;
        }
        visible += 1;
        soft_alpha += usize::from(c.a < 250);
        let high = c.r.max(c.g).max(c.b);
        let low = c.r.min(c.g).min(c.b);
        chromatic += usize::from(high - low > 12);
        if high <= 45 {
            dark += 1;
            lo += c.luma() as u64;
        }
        if low >= 210 {
            light += 1;
            hi += c.luma() as u64;
        }
        let bin = |v: u8| (v as usize + 8) / 17;
        bins[bin(c.r) * 256 + bin(c.g) * 16 + bin(c.b)] += 1;
        // Comparar ambos lados a mayor distancia para distinguir una rampa
        // de color de un área plana con pequeñas variaciones de compresión.
        if x >= radius
            && y >= radius
            && x < img.width.saturating_sub(radius)
            && y < img.height.saturating_sub(radius)
        {
            for (dx, dy) in [(radius, 0), (0, radius)] {
                let a = img.get_pixel(x - dx, y - dy);
                let b = img.get_pixel(x + dx, y + dy);
                if a.a < 128 || b.a < 128 {
                    continue;
                }
                let d = contrast(a, b);
                let mid = |u: u8, v: u8| u.midpoint(v);
                let average = Color::new(mid(a.r, b.r), mid(a.g, b.g), mid(a.b, b.b), 255);
                if (5..=80).contains(&d) && contrast(average, c) <= 3 {
                    gradients += 1;
                    break;
                }
            }
        }
        let mut noisy = true;
        for (nx, ny) in [(x + 1, y), (x, y + 1)] {
            if nx >= img.width || ny >= img.height {
                noisy = false;
                continue;
            }
            let other = img.get_pixel(nx, ny);
            if other.a < 128 {
                noisy = false;
                continue;
            }
            let d = contrast(c, other);
            pairs += 1;
            equal += usize::from(d == 0);
            flat += usize::from(d <= 6);
            mild += usize::from(d <= 24);
            strong += usize::from(d > 40);
            noisy &= d > 10;
        }
        textured += usize::from(noisy);
    }
    let n = visible.max(1) as f64;
    let m = pairs.max(1) as f64;
    bins.sort_unstable_by(|a, b| b.cmp(a));
    let mass = |k| bins[..k].iter().sum::<u32>() as f64 / n;
    let distinct = bins.iter().take_while(|&&x| x != 0).count();
    let features = [
        mass(8),
        mass(32),
        equal as f64 / m,
        flat as f64 / m,
        mild as f64 / m,
        (strong as f64 / m * 4.).min(1.),
        (dark + light) as f64 / n,
        (chromatic as f64 / n * 4.).min(1.),
        textured as f64 / n,
        (distinct.max(1) as f64).log2() / 12.,
        ((gradients + alpha_ramps) as f64 / n).min(1.),
    ];
    let threshold = if dark > 0 && light > 0 {
        ((lo / dark as u64 + hi / light as u64).div_ceil(2)) as u8
    } else {
        128
    };
    Analysis {
        features,
        visible,
        dark,
        light,
        chromatic,
        soft_alpha,
        threshold,
    }
}

pub fn distance(a: &Features, b: &Features) -> f64 {
    a.iter().zip(b).map(|(a, b)| (a - b) * (a - b)).sum()
}

impl Analysis {
    /// Los perfiles que descartan tonos o fuerzan la cuadrícula exigen
    /// evidencia adicional incluso si su centroide es el más cercano.
    pub fn predict(&self, prototypes: &[(Preset, Features)]) -> Preset {
        if self.visible == 0 || (self.features[9] == 0. && self.features[10] < 0.02) {
            return Preset::Logo;
        }
        let monochrome =
            self.dark > 0 && self.light > 0 && self.chromatic == 0 && self.features[6] >= 0.80;
        let grid = self.soft_alpha == 0
            && self.features[9] <= 0.5
            && self.features[4] - self.features[2] < 0.02
            && self.features[5] >= 0.12;
        prototypes
            .iter()
            .filter(|(preset, _)| match preset {
                Preset::PixelArt => grid && !monochrome,
                Preset::Binary => monochrome,
                _ => true,
            })
            .min_by(|a, b| {
                distance(&a.1, &self.features).total_cmp(&distance(&b.1, &self.features))
            })
            .map_or(Preset::Logo, |x| x.0)
    }
}

/// Ajustes concretos y editables. La eliminación de fondo es siempre optativa.
pub fn recommend(img: &ColorImage) -> (Preset, Config) {
    recommend_from(img, &analyze(img))
}

/// Reutiliza las medidas al consultar también los ejemplos del usuario.
pub fn recommend_from(img: &ColorImage, data: &Analysis) -> (Preset, Config) {
    let mut preset = data.predict(PROTOTYPES);
    // Una firma de color pequeña puede quedar fuera de la muestra.
    if preset == Preset::Binary
        && img
            .pixels
            .as_chunks::<4>()
            .0
            .iter()
            .any(|&[r, g, b, a]| a >= 128 && r.max(g).max(b) - r.min(g).min(b) > 12)
    {
        preset = Preset::Logo;
    }
    let mut cfg = Config::from_preset(preset);
    let side = img.width.min(img.height);
    match preset {
        Preset::Logo => {
            // Conservar marcas finas y reducir el error de redondeo en manejadores cortos.
            cfg.fit.epsilon = match side {
                0..=128 => 0.65,
                129..=256 => 0.85,
                _ => 1.05,
            };
            cfg.filter_speckle = match side {
                0..=96 => 0,
                97..=256 => 3,
                _ => 6,
            };
            cfg.svg.precision = 3;
            if data.features[3] < 0.70 {
                cfg.color_threshold = 0.055;
            }
        }
        Preset::Binary => {
            cfg.binary_threshold = data.threshold;
            if side <= 192 {
                cfg.fit.epsilon = 0.6;
            }
        }
        Preset::Photo => {
            cfg.max_colors = 48;
            cfg.levels = 2;
            cfg.filter_speckle = if side >= 900 { 16 } else { 8 };
            if data.features[8] > 0.25 {
                cfg.color_threshold = 0.075;
            }
        }
        Preset::Poster => {
            cfg.levels = 2;
            cfg.max_colors = if data.features[1] < 0.65 { 32 } else { 24 };
            if side < 300 {
                cfg.filter_speckle = 3;
                cfg.fit.epsilon = 0.85;
            }
        }
        Preset::PixelArt => {}
    }
    (preset, cfg)
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::{FitMode, Layout};

    fn sample(n: u32, mut pixel: impl FnMut(u32, u32) -> [u8; 4]) -> ColorImage {
        let mut data = Vec::with_capacity((n * n * 4) as usize);
        for y in 0..n {
            for x in 0..n {
                data.extend_from_slice(&pixel(x, y));
            }
        }
        ColorImage::from_rgba(n, n, data).unwrap()
    }

    #[test]
    fn flat_mark_keeps_ink_and_small_details() {
        let img = sample(96, |x, y| {
            if x > 24 && x < 74 && y > 20 && y < 82 {
                [31, 86, 162, 255]
            } else {
                [255; 4]
            }
        });
        let (kind, cfg) = recommend(&img);
        assert_eq!(kind, Preset::Logo);
        assert_eq!(cfg.filter_speckle, 0);
        assert_eq!(cfg.svg.precision, 3);
        assert!(cfg.auto_palette);
        assert_eq!(cfg.fit.mode, FitMode::Spline);
    }

    #[test]
    fn line_art_threshold_is_adaptive_and_protects_small_colored_marks() {
        let mut img = sample(384, |x, y| {
            if (x + y) % 49 < 5 {
                [24, 24, 24, 255]
            } else {
                [245, 245, 245, 255]
            }
        });
        let (kind, cfg) = recommend(&img);
        assert_eq!(kind, Preset::Binary);
        assert!((133..=135).contains(&cfg.binary_threshold));
        img.pixels[..4].copy_from_slice(&[244, 60, 50, 255]);
        assert_ne!(recommend(&img).0, Preset::Binary);
    }

    #[test]
    fn grid_uses_integer_geometry() {
        let img = sample(64, |x, y| {
            if (x / 3 + y / 3) % 2 == 0 {
                [20, 150, 240, 255]
            } else {
                [245, 160, 10, 255]
            }
        });
        let (kind, cfg) = recommend(&img);
        assert_eq!(kind, Preset::PixelArt);
        assert_eq!(cfg.fit.mode, FitMode::Pixel);
        assert_eq!(cfg.fit.epsilon, 0.);
        assert_eq!(cfg.fit.smooth_iterations, 0);
    }

    #[test]
    fn distinguishes_smooth_gradient_from_texture() {
        let img = sample(256, |x, y| [x as u8, (255 - x) as u8, y as u8, 255]);
        assert_eq!(recommend(&img).0, Preset::Poster);
        let mut seed = 1_u32;
        let noise = sample(192, |_, _| {
            seed = seed.wrapping_mul(1664525).wrapping_add(1013904223);
            let [r, g, b, _] = seed.to_le_bytes();
            [r, g, b, 255]
        });
        let (kind, cfg) = recommend(&noise);
        assert_eq!(kind, Preset::Photo);
        assert_eq!(cfg.layout, Layout::Stacked);
        assert!(cfg.max_colors > 0);
    }

    #[test]
    fn ignores_transparent_rgb_and_handles_a_single_pixel() {
        let img = sample(64, |x, y| [x as u8, y as u8, 220, 0]);
        assert_eq!(recommend(&img).0, Preset::Logo);
        let single = sample(1, |_, _| [8, 8, 8, 255]);
        assert!(analyze(&single).features.iter().all(|v| v.is_finite()));
        assert_eq!(recommend(&single).0, Preset::Logo);
    }
}
