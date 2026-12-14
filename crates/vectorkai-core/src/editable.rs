//! Exportación para edición: una región conectada por objeto, con relleno
//! continuo solo si el ajuste explica las muestras interiores del original.
use crate::{
    ir::{PointF64 as P, OUTSIDE},
    Color, ColorImage, ColorMode, Config, FitMode, LabelMap, LayerGroup,
};
use std::fmt::Write;

mod geometry;
mod paint;
use paint::{Guide, Paint};

#[derive(Default)]
struct Region {
    lo: [u32; 2],
    hi: [u32; 2],
    count: usize,
    inside: usize,
    alpha_shadow: bool,
    sum: [u64; 2],
    samples: Vec<(P, Color)>,
    edge: Vec<P>,
}

impl Region {
    fn center(&self) -> P {
        P::new(
            (self.lo[0] as f64 + self.hi[0] as f64) * 0.5,
            (self.lo[1] as f64 + self.hi[1] as f64) * 0.5,
        )
    }
    fn radii(&self) -> P {
        P::new(
            (self.hi[0] - self.lo[0]) as f64 * 0.5,
            (self.hi[1] - self.lo[1]) as f64 * 0.5,
        )
    }
}

fn difference(a: Color, b: Color) -> u8 {
    a.r.abs_diff(b.r)
        .max(a.g.abs_diff(b.g))
        .max(a.b.abs_diff(b.b))
}

fn neighbors(i: usize, w: usize, n: usize) -> impl Iterator<Item = usize> {
    let x = i % w;
    [
        (x > 0).then_some(i.wrapping_sub(1)),
        (x + 1 < w).then_some(i + 1),
        (i >= w).then_some(i.wrapping_sub(w)),
        (i < n - w).then_some(i.wrapping_add(w)),
    ]
    .into_iter()
    .flatten()
}

// Los PNG recortados pueden incluir una sombra negra cuya opacidad
// máxima queda por debajo del corte de figura. Buscarla por separado
// para no incorporar los bordes suavizados de las letras.
fn alpha_shadows(
    img: &ColorImage,
    labels: &mut [u32],
    parts: &mut Vec<Region>,
    stack: &mut Vec<usize>,
) {
    let w = img.width as usize;
    let n = labels.len();
    let candidate = |i: usize| {
        let c = img.get_pixel((i % w) as u32, (i / w) as u32);
        (3..128).contains(&c.a) && c.r.max(c.g).max(c.b) <= 8
    };
    let mut seen = vec![false; n];
    for start in 0..n {
        if seen[start] || labels[start] != OUTSIDE || !candidate(start) {
            continue;
        }
        seen[start] = true;
        stack.clear();
        stack.push(start);
        let mut touching = false;
        let mut head = 0;
        while head < stack.len() {
            let i = stack[head];
            head += 1;
            for j in neighbors(i, w, n) {
                if labels[j] != OUTSIDE {
                    touching = true;
                } else if !seen[j] && candidate(j) {
                    seen[j] = true;
                    stack.push(j);
                }
            }
        }
        if !touching && stack.len() >= 48 && parts.len() < 512 {
            for &i in stack.iter() {
                labels[i] = parts.len() as u32;
            }
            parts.push(Region {
                lo: [img.width, img.height],
                alpha_shadow: true,
                ..Default::default()
            });
        }
    }
}

fn regions(img: &ColorImage, cfg: &Config) -> Option<(LabelMap, Vec<Region>)> {
    let w = img.width as usize;
    let n = img.pixels.len() / 4;
    if n > 12_000_000 || w < 3 || img.height < 3 {
        return None;
    }
    let binary = cfg.color_mode == ColorMode::Binary;
    let color = |i: usize| {
        let c = img.get_pixel((i % w) as u32, (i / w) as u32);
        if !binary {
            return c;
        }
        let t = if c.luma() < cfg.binary_threshold as f64 {
            0
        } else {
            255
        };
        Color::new(t, t, t, c.a)
    };
    let limit = (cfg.color_threshold * 270.).clamp(9., 22.) as u8;
    let white = |c: Color| c.r.min(c.g).min(c.b) >= 252;
    let on_white = !binary
        && [0, w - 1, n - w, n - 1]
            .iter()
            .all(|&i| color(i).a == 255 && white(color(i)));
    let mut labels = vec![OUTSIDE; n];
    let mut stack = Vec::new();
    let mut regions = Vec::new();
    let mut loose = Vec::new();
    const BORDER: u32 = OUTSIDE - 1;
    for start in 0..n {
        if labels[start] != OUTSIDE || color(start).a < cfg.alpha_threshold {
            continue;
        }
        let label = regions.len() as u32;
        stack.clear();
        stack.push(start);
        labels[start] = label;
        let mut head = 0;
        let mut core = false;
        while head < stack.len() {
            let i = stack[head];
            head += 1;
            let c = color(i);
            let mut degree = 0;
            for j in neighbors(i, w, n) {
                if labels[j] == label {
                    degree += 1;
                    continue;
                }
                if labels[j] != OUTSIDE {
                    continue;
                }
                let d = color(j);
                if d.a >= cfg.alpha_threshold
                    && difference(c, d) <= limit
                    && (!on_white || white(c) == white(d))
                {
                    degree += 1;
                    labels[j] = label;
                    stack.push(j);
                }
            }
            core |= degree == 4;
        }
        // Las franjas de antialias sin núcleo no deben crear tintas propias.
        let thin_mix = !core
            && !binary
            && stack.iter().any(|&i| {
                let c = color(i);
                [1, w].into_iter().any(|step| {
                    if i < step || i >= n - step || (step == 1 && (i % w == 0 || i % w == w - 1)) {
                        return false;
                    }
                    let a = color(i - step);
                    let b = color(i + step);
                    a.a >= 128
                        && b.a >= 128
                        && crate::colorfit::blend(a, b, c, 14.)
                            .is_some_and(|t| t > 0.04 && t < 0.96)
                })
            });
        if thin_mix || (!binary && !core && stack.len() < cfg.filter_speckle.clamp(2, 8)) {
            for &i in &stack {
                labels[i] = BORDER;
                loose.push(i);
            }
            if loose.len() > n / 8 + 48 {
                return None;
            }
        } else {
            if regions.len() >= 512 {
                return None;
            }
            regions.push(Region {
                lo: [img.width, img.height],
                ..Default::default()
            });
        }
    }
    // Resolver en rondas simultáneas, sin sesgo izquierda/derecha.
    for _ in 0..3 {
        if loose.is_empty() {
            break;
        }
        let mut changes = Vec::new();
        for &i in &loose {
            let c = color(i);
            if let Some(j) = neighbors(i, w, n)
                .filter(|&j| labels[j] < BORDER)
                .min_by_key(|&j| difference(c, color(j)))
            {
                changes.push((i, labels[j]));
            }
        }
        for (i, l) in changes {
            labels[i] = l;
        }
        loose.retain(|&i| labels[i] == BORDER);
    }
    if !binary && [0, w - 1, n - w, n - 1].iter().all(|&i| color(i).a == 0) {
        alpha_shadows(img, &mut labels, &mut regions, &mut stack);
    }
    if !loose.is_empty() || regions.is_empty() {
        return None;
    }
    for (i, &l) in labels.iter().enumerate() {
        if l == OUTSIDE {
            continue;
        }
        let r = &mut regions[l as usize];
        let xy = [(i % w) as u32, (i / w) as u32];
        for (k, v) in xy.into_iter().enumerate() {
            r.sum[k] += v as u64;
            r.lo[k] = r.lo[k].min(v);
            r.hi[k] = r.hi[k].max(v + 1);
        }
        r.count += 1;
    }
    for (i, &l) in labels.iter().enumerate() {
        if l == OUTSIDE {
            continue;
        }
        let r = &mut regions[l as usize];
        let p = P::new((i % w) as f64 + 0.5, (i / w) as f64 + 0.5);
        let inner = i >= w
            && i < n - w
            && i % w != 0
            && i % w != w - 1
            && neighbors(i, w, n).all(|j| labels[j] == l);
        if !inner && r.edge.len() < 8192 {
            r.edge.push(p);
        }
        // Descartar del cálculo de color píxeles de antialias reasignados.
        let stable = inner && neighbors(i, w, n).all(|j| difference(color(i), color(j)) <= limit);
        if stable || r.count < 15 {
            if r.inside.is_multiple_of(r.count.div_ceil(4096)) {
                let c = color(i);
                let value = if r.alpha_shadow {
                    let v = 255 - c.a;
                    Color::new(v, v, v, 255)
                } else {
                    c
                };
                r.samples.push((p, value));
            }
            r.inside += 1;
        }
    }
    for r in &mut regions {
        if r.samples.is_empty() {
            for &p in r.edge.iter().take(128) {
                r.samples.push((p, color(p.y as usize * w + p.x as usize)));
            }
        }
    }
    Some((
        LabelMap {
            width: img.width,
            height: img.height,
            labels,
            colors: Vec::new(),
        },
        regions,
    ))
}

/// Señal de calibración para las muestras etiquetadas del entrenador.
pub fn gradient_score(img: &ColorImage) -> f64 {
    let Some((_, parts)) = regions(img, &Config::default()) else {
        return 0.;
    };
    parts
        .iter()
        .map(|r| paint::estimate(r).score)
        .fold(0., f64::max)
}

pub struct Output {
    pub svg: String,
    pub layers: Vec<LayerGroup>,
    pub gradients: usize,
    pub removed: bool,
}

fn gradient(out: &mut String, paint: Paint, id: usize) {
    let mut middle = String::new();
    let (tag, coords, start, end, opacity, fade) = match paint {
        Paint::Advanced(guide, c, k, d) => {
            if let Some((offset, color)) = k {
                let _ = writeln!(
                    middle,
                    r#"      <stop offset="{offset:.4}" stop-color="{}" stop-opacity="1.0000"/>"#,
                    color.to_hex()
                );
            }
            match guide {
                Guide::Line(a, b) => (
                    "linearGradient",
                    format!(
                        r#"gradientUnits="userSpaceOnUse" x1="{:.4}" y1="{:.4}" x2="{:.4}" y2="{:.4}""#,
                        a.x, a.y, b.x, b.y
                    ),
                    c,
                    d,
                    1.,
                    1.,
                ),
                Guide::Center(p) => (
                    "radialGradient",
                    format!(r#"cx="{:.4}" cy="{:.4}" r="50%""#, p.x, p.y),
                    c,
                    d,
                    1.,
                    1.,
                ),
            }
        }
        Paint::Solid => return,
        Paint::Linear(a, b, c, d) => (
            "linearGradient",
            format!(
                r#"gradientUnits="userSpaceOnUse" x1="{:.4}" y1="{:.4}" x2="{:.4}" y2="{:.4}""#,
                a.x, a.y, b.x, b.y
            ),
            c,
            d,
            1.,
            1.,
        ),
        Paint::Radial(c, d) => (
            "radialGradient",
            r#"cx="50%" cy="50%" r="50%""#.to_string(),
            c,
            d,
            1.,
            1.,
        ),
        Paint::Shadow(alpha) => (
            "radialGradient",
            r#"cx="50%" cy="50%" r="50%""#.to_string(),
            Color::default(),
            Color::default(),
            alpha,
            0.,
        ),
    };
    let _ = writeln!(
        out,
        r#"    <{tag} id="grad-{id}" {coords}>
      <stop offset="0" stop-color="{}" stop-opacity="{opacity:.4}"/>
{middle}      <stop offset="1" stop-color="{}" stop-opacity="{fade:.4}"/>
    </{tag}>"#,
        start.to_hex(),
        end.to_hex()
    );
}

/// Si las rampas no explican los tonos de la imagen se conserva el motor clásico.
pub fn trace(img: &ColorImage, cfg: &Config, remove: bool) -> Option<Output> {
    if cfg.fit.mode == FitMode::Pixel {
        return None;
    }
    let (mut map, parts) = regions(img, cfg)?;
    let mut fits = Vec::new();
    let mut gradients = 0;
    let mut defs = String::new();
    let first = map.labels[0];
    let w = img.width as usize;
    let n = map.labels.len();
    let same_border = (0..w).all(|x| map.labels[x] == first && map.labels[n - w + x] == first)
        && (0..n)
            .step_by(w)
            .all(|i| map.labels[i] == first && map.labels[i + w - 1] == first);
    let backdrop = same_border && first != OUTSIDE;
    if remove && !same_border {
        return None;
    }
    let remove = remove && backdrop;
    for (i, r) in parts.iter().enumerate() {
        let mut fit = paint::estimate(r);
        if fit.score < crate::auto_model::MIN_GRADIENT_SCORE {
            if fit.deviation > 8. && !r.alpha_shadow {
                return None;
            }
            fit.paint = Paint::Solid;
        }
        if remove && i == first as usize && !matches!(fit.paint, Paint::Solid) {
            return None;
        }
        if let Paint::Radial(a, b) = fit.paint {
            let gray = |c: Color| c.r.max(c.g).max(c.b) - c.r.min(c.g).min(c.b) <= 5;
            if (r.alpha_shadow
                || (backdrop
                    && i != first as usize
                    && parts[first as usize]
                        .samples
                        .first()
                        .is_some_and(|(_, bg)| bg.r.min(bg.g).min(bg.b) > 250)))
                && gray(a)
                && gray(b)
                && b.r >= 244
                && a.r >= 144
                && b.r > a.r
                && (r.count as f64 / (r.radii().x * r.radii().y) - std::f64::consts::PI).abs()
                    < 0.18
            {
                fit.paint = Paint::Shadow(1. - a.luma() / 255.);
            }
        }
        if r.alpha_shadow && !matches!(fit.paint, Paint::Shadow(_)) {
            fit.paint = Paint::Solid;
        }
        if !matches!(fit.paint, Paint::Solid) {
            gradient(&mut defs, fit.paint, i);
            gradients += 1;
        }
        map.colors.push(fit.mean);
        fits.push(fit);
    }
    if remove && parts.len() == 1 {
        return None;
    }
    // Límite manual de paleta: no introducir colores adicionales a escondidas.
    if !cfg.auto_palette && cfg.max_colors > 0 {
        let flat: std::collections::HashSet<_> = map.colors.iter().copied().collect();
        if flat.len() > cfg.max_colors {
            return None;
        }
    }
    // Un hueco dentro de una letra limita con una sola región. Si intervienen
    // más tintas puede ser un objeto blanco superpuesto y se debe conservar.
    let mut holes = vec![false; parts.len()];
    if backdrop && matches!(fits[first as usize].paint, Paint::Solid) {
        for (id, r) in parts.iter().enumerate() {
            if id == first as usize
                || !matches!(fits[id].paint, Paint::Solid)
                || difference(map.colors[id], map.colors[first as usize]) > 2
                || r.edge.len() >= 8192
            {
                continue;
            }
            let mut adjacent = r
                .edge
                .iter()
                .flat_map(|p| neighbors(p.y as usize * w + p.x as usize, w, n))
                .map(|j| map.labels[j])
                .filter(|&l| l != id as u32);
            if let Some(parent) = adjacent.next() {
                holes[id] = parent != OUTSIDE && parent != first && adjacent.all(|l| l == parent);
            }
        }
    }
    let options = cfg.fit;
    let mut doc = crate::mosaic::compose_mosaic_with_image(&map, options, Some(img));
    let mut out = format!(
        r#"<svg xmlns="http://www.w3.org/2000/svg" xmlns:inkscape="http://www.inkscape.org/namespaces/inkscape" viewBox="0 0 {0} {1}" width="{0}" height="{1}">"#,
        img.width, img.height
    );
    out.push('\n');
    if !defs.is_empty() {
        let _ = writeln!(out, "  <defs>\n{defs}  </defs>");
    }
    let mut layers = Vec::new();
    let is_bg = |id: u32| backdrop && id == first;
    doc.shapes.sort_by_key(|s| {
        (
            !is_bg(s.region_id),
            !matches!(fits[s.region_id as usize].paint, Paint::Shadow(_)),
        )
    });
    for shape in &doc.shapes {
        let i = shape.region_id as usize;
        let r = &parts[i];
        let paint = fits[i].paint;
        let bg = is_bg(shape.region_id);
        // Fondo completo detrás de las formas. Los huecos de cada letra
        // siguen en el trazado compuesto con regla par-impar.
        if bg && remove {
            continue;
        }
        if holes[i] || (r.alpha_shadow && !matches!(paint, Paint::Shadow(_))) {
            continue;
        }
        let fill = if matches!(paint, Paint::Solid) {
            shape.color.to_hex()
        } else {
            format!("url(#grad-{i})")
        };
        let center = r.center();
        let rad = r.radii();
        let (kind, element) = if bg {
            (
                "Fondo",
                format!(
                    r#"rect x="0" y="0" width="{}" height="{}""#,
                    img.width, img.height
                ),
            )
        } else if matches!(paint, Paint::Shadow(_)) {
            (
                "Sombra",
                format!(
                    r#"ellipse cx="{}" cy="{}" rx="{}" ry="{}""#,
                    center.x, center.y, rad.x, rad.y
                ),
            )
        } else {
            use geometry::Geometry;
            let geom = if shape.subpaths.len() == 1 {
                geometry::detect(r)
            } else {
                Geometry::Contour
            };
            match geom {
                Geometry::Circle(center, radius) => (
                    "Circulo",
                    format!(
                        r#"circle cx="{:.3}" cy="{:.3}" r="{radius:.3}""#,
                        center.x, center.y
                    ),
                ),
                Geometry::Rect => {
                    let square =
                        geometry::is_square(r, img, backdrop.then(|| map.colors[first as usize]));
                    let (x, y) = if square {
                        let side = (rad.x + rad.y) * 0.5;
                        (side, side)
                    } else {
                        (rad.x, rad.y)
                    };
                    (
                        if square { "Cuadrado" } else { "Rectangulo" },
                        format!(
                            r#"rect x="{}" y="{}" width="{}" height="{}""#,
                            center.x - x,
                            center.y - y,
                            x * 2.,
                            y * 2.
                        ),
                    )
                }
                Geometry::Polygon(points) => {
                    let corners = points
                        .iter()
                        .map(|p| format!("{:.3},{:.3}", p.x, p.y))
                        .collect::<Vec<_>>()
                        .join(" ");
                    (
                        match points.len() {
                            3 => "Triangulo",
                            4 => "Cuadrado",
                            _ => "Hexagono",
                        },
                        format!(r#"polygon points="{corners}""#),
                    )
                }
                Geometry::Contour => (
                    "Contorno",
                    format!(
                        r#"path fill-rule="evenodd" d="{}""#,
                        crate::svg::path_data(shape, cfg.svg.precision)
                    ),
                ),
            }
        };
        let num = layers.len() + 1;
        let grad = if matches!(
            paint,
            Paint::Radial(..) | Paint::Linear(..) | Paint::Advanced(..)
        ) {
            "-Degradado"
        } else {
            ""
        };
        let id = format!("{kind}{grad}-{num:03}");
        let label = id.replace('-', " ");
        let hex = shape.color.to_hex();
        let _ = writeln!(
            out,
            r#"  <g id="{id}" inkscape:groupmode="layer" inkscape:label="{label}" data-color="{hex}" data-shapes="1">
    <{element} id="obj-{num:03}" fill="{fill}"/>
  </g>"#
        );
        layers.push(LayerGroup {
            id,
            label,
            color: shape.color,
            is_background: bg,
            shape_indices: vec![num - 1],
            total_area: r.count as f64,
        });
    }
    if layers.is_empty() {
        return None;
    }
    out.push_str("</svg>\n");
    Some(Output {
        svg: out,
        layers,
        gradients,
        removed: remove,
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    fn sample(f: impl Fn(i32, i32) -> [u8; 4]) -> ColorImage {
        let mut bytes = Vec::new();
        for y in 0..100 {
            for x in 0..120 {
                bytes.extend_from_slice(&f(x, y));
            }
        }
        ColorImage::from_rgba(120, 100, bytes).unwrap()
    }
    #[test]
    fn editable_triangle_with_three_vertices_and_ramp() {
        let image = sample(|x, y| {
            if x >= 16 && y >= 12 && x + y <= 100 {
                [30 + x as u8 * 2, 80, 164, 255]
            } else {
                [255, 255, 255, 255]
            }
        });
        let out = trace(&image, &Config::default(), true).unwrap();
        assert_eq!(out.gradients, 1);
        assert!(out.svg.contains("Triangulo-Degradado"));
        let coords = out
            .svg
            .split("polygon points=\"")
            .nth(1)
            .unwrap()
            .split('"')
            .next()
            .unwrap();
        assert_eq!(coords.split_whitespace().count(), 3);
    }
    #[test]
    fn truncated_triangle_stays_a_contour() {
        let image = sample(|x, y| {
            if (16..64).contains(&x) && y >= 12 && x + y <= 100 {
                [10, 140, 80, 255]
            } else {
                [255, 255, 255, 255]
            }
        });
        let out = trace(&image, &Config::default(), true).unwrap();
        assert!(out.svg.contains("<path ") && !out.svg.contains("Triangulo"));
    }
    #[test]
    fn three_colors_at_an_oblique_angle() {
        let img = sample(|x, y| {
            let t = (2. * x as f64 + y as f64 + 1.5) / 340.;
            let a = (1. - t / 0.4).max(0.);
            let b = ((t - 0.4) / 0.6).max(0.);
            [
                (20. + 190. * a).round() as u8,
                (25. + 185. * (1. - a - b)).round() as u8,
                (30. + 173. * b).round() as u8,
                255,
            ]
        });
        let out = trace(&img, &Config::default(), false).unwrap();
        assert!(out.svg.contains("linearGradient"));
        assert_eq!(out.svg.matches("<stop ").count(), 3);
        assert!(out.svg.contains("offset=\"0.4000\""), "{}", out.svg);
    }
    #[test]
    fn off_center_glow() {
        let img = sample(|x, y| {
            let t = ((x as f64 + 0.5 - 36.) / 60.)
                .hypot((y as f64 + 0.5 - 65.) / 50.)
                .min(1.);
            [
                (230. - 178. * t).round() as u8,
                48,
                (32. + 162. * t).round() as u8,
                255,
            ]
        });
        let out = trace(&img, &Config::default(), false).unwrap();
        assert!(
            out.svg.contains(r#"cx="0.3000" cy="0.6500""#),
            "{}",
            out.svg
        );
        assert_eq!(out.svg.matches("<stop ").count(), 2);
    }

    #[test]
    fn isolated_shadow_on_transparent_png_stays_translucent() {
        let img = sample(|x, y| {
            let d = ((x - 60) as f64 / 46.).hypot((y - 83) as f64 / 11.);
            if (34..86).contains(&x) && (10..62).contains(&y) {
                [42, 155, 210, 255]
            } else {
                [0, 0, 0, (64. * (1. - d)).max(0.).round() as u8]
            }
        });
        let result = trace(&img, &Config::default(), true).unwrap();
        assert!(!result.removed);
        assert_eq!(result.layers.len(), 2);
        assert_eq!(result.gradients, 1);
        assert!(result.svg.contains("Sombra-001") && result.svg.contains("Cuadrado-002"));
        assert!(result.svg.contains("stop-opacity=\"0.0000\""));
    }
    #[test]
    fn interior_white_across_two_colors_is_an_object() {
        let img = sample(|x, y| {
            if !(15..105).contains(&x)
                || !(10..90).contains(&y)
                || ((35..85).contains(&x) && (38..62).contains(&y))
            {
                [255; 4]
            } else if x < 60 {
                [0, 48, 90, 255]
            } else {
                [218, 80, 24, 255]
            }
        });
        let result = trace(&img, &Config::default(), true).unwrap();
        assert!(result.removed);
        assert_eq!(result.layers.len(), 3);
        assert_eq!(result.gradients, 0);
        assert!(result.svg.contains("fill=\"#ffffff\""));
    }
    #[test]
    fn keep_an_intentional_one_pixel_difference() {
        let img = sample(|x, y| {
            if (10..81).contains(&x) && (10..80).contains(&y) {
                [45, 89, 132, 255]
            } else {
                [255; 4]
            }
        });
        let output = trace(&img, &Config::default(), false).unwrap();
        assert!(
            output.svg.contains("Rectangulo-002")
                && output.svg.contains(r#"width="71" height="70""#)
        );
    }

    #[test]
    fn preserve_pixel_art_and_reject_unexplained_fill() {
        let img = sample(|x, y| [x as u8, (y * 2) as u8, 75, 255]);
        assert!(trace(&img, &Config::default(), false).is_none());
        let img = sample(|x, _| [x as u8, 65, 75, 255]);
        assert!(trace(&img, &Config::from_preset(crate::Preset::PixelArt), false).is_none());
        assert_eq!(trace(&img, &Config::default(), false).unwrap().gradients, 1);
        assert!(trace(&img, &Config::default(), true).is_none());
    }
}
