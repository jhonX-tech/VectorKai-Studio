//! Identificación y agrupación semántica de capas (`<g>`) para salida SVG.
//!
//! Detecta automáticamente:
//! - Capa de fondo (región que cubre gran parte del lienzo o toca >= 3 bordes).
//! - Agrupación por similitud perceptual OKLab (mismo color = misma capa lógica).
//! - Orden z (pintor): fondo primero, formas grandes en medio, detalles encima.
//! - Nombres legibles en español compatibles con Inkscape, Illustrator y Figma.

use crate::ir::{Color, PathCmd, PointF64, VectorDoc, VectorShape};
use crate::oklab::Oklab;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum LayerMode {
    /// Agrupa formas por color perceptual OKLab y separa fondo / detalles.
    Color,
    /// Una capa por forma individual (ordenada de atrás hacia adelante).
    Shape,
    /// Sin etiquetas `<g>`, trazados planos dentro de `<svg>`.
    Flat,
}

#[derive(Debug, Clone)]
pub struct LayerGroup {
    pub id: String,
    pub label: String,
    pub color: Color,
    pub is_background: bool,
    pub shape_indices: Vec<usize>,
    pub total_area: f64,
}

#[derive(Debug, Clone, Copy)]
pub struct ShapeMetrics {
    pub min_x: f64,
    pub min_y: f64,
    pub max_x: f64,
    pub max_y: f64,
    pub abs_area: f64,
    pub touches_edges: u8,
}

pub fn compute_shape_metrics(shape: &VectorShape, width: u32, height: u32) -> ShapeMetrics {
    let mut min_x = f64::INFINITY;
    let mut min_y = f64::INFINITY;
    let mut max_x = f64::NEG_INFINITY;
    let mut max_y = f64::NEG_INFINITY;
    let mut total_area = 0.0;

    for sp in &shape.subpaths {
        let mut pts = Vec::new();
        for cmd in sp {
            match *cmd {
                PathCmd::MoveTo(p) | PathCmd::LineTo(p) => {
                    update_bounds(p, &mut min_x, &mut min_y, &mut max_x, &mut max_y);
                    pts.push(p);
                }
                PathCmd::CubicTo(c1, c2, p) => {
                    update_bounds(c1, &mut min_x, &mut min_y, &mut max_x, &mut max_y);
                    update_bounds(c2, &mut min_x, &mut min_y, &mut max_x, &mut max_y);
                    update_bounds(p, &mut min_x, &mut min_y, &mut max_x, &mut max_y);
                    pts.push(p);
                }
                PathCmd::Close => {}
            }
        }
        if pts.len() >= 3 {
            total_area += shoelace_area(&pts).abs();
        }
    }

    if !min_x.is_finite() {
        return ShapeMetrics {
            min_x: 0.0,
            min_y: 0.0,
            max_x: 0.0,
            max_y: 0.0,
            abs_area: 0.0,
            touches_edges: 0,
        };
    }

    let eps = 0.75;
    let w = width as f64;
    let h = height as f64;
    let mut edges = 0u8;
    if min_x <= eps {
        edges += 1;
    }
    if min_y <= eps {
        edges += 1;
    }
    if max_x >= w - eps {
        edges += 1;
    }
    if max_y >= h - eps {
        edges += 1;
    }

    ShapeMetrics {
        min_x,
        min_y,
        max_x,
        max_y,
        abs_area: total_area,
        touches_edges: edges,
    }
}

#[inline]
fn update_bounds(p: PointF64, min_x: &mut f64, min_y: &mut f64, max_x: &mut f64, max_y: &mut f64) {
    if p.x < *min_x {
        *min_x = p.x;
    }
    if p.y < *min_y {
        *min_y = p.y;
    }
    if p.x > *max_x {
        *max_x = p.x;
    }
    if p.y > *max_y {
        *max_y = p.y;
    }
}

fn shoelace_area(pts: &[PointF64]) -> f64 {
    let mut sum = 0.0;
    let n = pts.len();
    for i in 0..n {
        let a = pts[i];
        let b = pts[(i + 1) % n];
        sum += a.x * b.y - b.x * a.y;
    }
    0.5 * sum
}

/// Construye las capas semánticas ordenadas de abajo hacia arriba (orden pintor).
pub fn build_layers(
    doc: &VectorDoc,
    mode: LayerMode,
    color_group_threshold: f64,
) -> Vec<LayerGroup> {
    if doc.shapes.is_empty() || mode == LayerMode::Flat {
        return Vec::new();
    }

    let canvas_area = (doc.width as f64 * doc.height as f64).max(1.0);
    let metrics: Vec<ShapeMetrics> = doc
        .shapes
        .iter()
        .map(|s| compute_shape_metrics(s, doc.width, doc.height))
        .collect();

    // Detectar qué formas pertenecen al fondo (nivel base, toca >= 3 bordes con área real >= 15%).
    let is_bg_shape = |idx: usize| -> bool {
        let m = metrics[idx];
        let shape = &doc.shapes[idx];
        let frac = shape.pixel_count as f64 / canvas_area;
        shape.level == 0 && m.touches_edges >= 3 && frac >= 0.15
    };

    if mode == LayerMode::Shape {
        let mut indices: Vec<usize> = (0..doc.shapes.len()).collect();
        indices.sort_by(|&a, &b| {
            let ba = is_bg_shape(a);
            let bb = is_bg_shape(b);
            doc.shapes[a]
                .level
                .cmp(&doc.shapes[b].level)
                .then_with(|| bb.cmp(&ba))
                .then_with(|| {
                    metrics[b]
                        .abs_area
                        .partial_cmp(&metrics[a].abs_area)
                        .unwrap_or(std::cmp::Ordering::Equal)
                })
        });

        return indices
            .into_iter()
            .enumerate()
            .map(|(i, sidx)| {
                let c = doc.shapes[sidx].color;
                let bg = is_bg_shape(sidx);
                let cname = color_name_es(c);
                let role = if bg { "Fondo" } else { "Forma" };
                LayerGroup {
                    id: format!("capa-{:02}-{}-{}", i + 1, slug(role), slug(cname)),
                    label: format!("{} - {} ({})", role, cname, c.to_hex()),
                    color: c,
                    is_background: bg,
                    shape_indices: vec![sidx],
                    total_area: metrics[sidx].abs_area,
                }
            })
            .collect();
    }

    // Modo Color: agrupar formas por color perceptual OKLab, manteniendo el fondo separado.
    let thresh_sq = color_group_threshold * color_group_threshold;
    struct Cluster {
        level: usize,
        lab: Oklab,
        color: Color,
        is_bg: bool,
        indices: Vec<usize>,
        total_area: f64,
    }

    let mut clusters: Vec<Cluster> = Vec::new();
    for (idx, shape) in doc.shapes.iter().enumerate() {
        let bg = is_bg_shape(idx);
        let lab = Oklab::from_color(shape.color);
        let area = metrics[idx].abs_area;

        let mut best_c: Option<usize> = None;
        let mut best_d = f64::INFINITY;
        for (ci, cl) in clusters.iter().enumerate() {
            if cl.level != shape.level || cl.is_bg != bg {
                continue;
            }
            let d = lab.dist_sq(cl.lab);
            if d <= thresh_sq && d < best_d {
                best_d = d;
                best_c = Some(ci);
            }
        }

        if let Some(ci) = best_c {
            clusters[ci].indices.push(idx);
            clusters[ci].total_area += area;
        } else {
            clusters.push(Cluster {
                level: shape.level,
                lab,
                color: shape.color,
                is_bg: bg,
                indices: vec![idx],
                total_area: area,
            });
        }
    }

    // Ordenar capas: fondo primero, luego mayor área primero (detalles al frente).
    clusters.sort_by(|a, b| {
        a.level
            .cmp(&b.level)
            .then_with(|| b.is_bg.cmp(&a.is_bg))
            .then_with(|| {
                b.total_area
                    .partial_cmp(&a.total_area)
                    .unwrap_or(std::cmp::Ordering::Equal)
            })
    });

    // Ordenar también las formas dentro de cada capa de mayor a menor área.
    clusters
        .into_iter()
        .enumerate()
        .map(|(i, mut cl)| {
            cl.indices.sort_by(|&a, &b| {
                metrics[b]
                    .abs_area
                    .partial_cmp(&metrics[a].abs_area)
                    .unwrap_or(std::cmp::Ordering::Equal)
            });
            let cname = color_name_es(cl.color);
            let frac = cl.total_area / canvas_area;
            let role = if cl.is_bg {
                "Fondo"
            } else if frac < 0.025 {
                "Detalles"
            } else {
                "Capa"
            };
            LayerGroup {
                id: format!("capa-{:02}-{}-{}", i + 1, slug(role), slug(cname)),
                label: format!("{} - {} ({})", role, cname, cl.color.to_hex()),
                color: cl.color,
                is_background: cl.is_bg,
                shape_indices: cl.indices,
                total_area: cl.total_area,
            }
        })
        .collect()
}

/// Nombre legible en español para cualquier color sRGB usando luminosidad y tono HSL.
pub fn color_name_es(c: Color) -> &'static str {
    let r = c.r as f64 / 255.0;
    let g = c.g as f64 / 255.0;
    let b = c.b as f64 / 255.0;

    let max = r.max(g).max(b);
    let min = r.min(g).min(b);
    let delta = max - min;
    let l = 0.5 * (max + min);

    if l < 0.14 {
        return "Negro";
    }
    if l > 0.90 {
        return "Blanco";
    }
    let s = if delta == 0.0 {
        0.0
    } else {
        delta / (1.0 - (2.0 * l - 1.0).abs())
    };
    if s < 0.12 {
        return if l < 0.45 { "Gris Oscuro" } else { "Gris" };
    }

    let mut hue = if delta == 0.0 {
        0.0
    } else if (max - r).abs() < 1e-9 {
        60.0 * (((g - b) / delta).rem_euclid(6.0))
    } else if (max - g).abs() < 1e-9 {
        60.0 * ((b - r) / delta + 2.0)
    } else {
        60.0 * ((r - g) / delta + 4.0)
    };
    if hue < 0.0 {
        hue += 360.0;
    }

    match hue {
        h if h < 18.0 || h >= 345.0 => "Rojo",
        h if h < 42.0 => {
            if l < 0.35 {
                "Marron"
            } else {
                "Naranja"
            }
        }
        h if h < 68.0 => "Amarillo",
        h if h < 160.0 => "Verde",
        h if h < 195.0 => "Turquesa",
        h if h < 255.0 => "Azul",
        h if h < 295.0 => "Violeta",
        _ => "Rosa",
    }
}

fn slug(s: &str) -> String {
    s.to_lowercase()
        .chars()
        .map(|c| if c.is_ascii_alphanumeric() { c } else { '-' })
        .collect::<String>()
        .trim_matches('-')
        .to_string()
}
