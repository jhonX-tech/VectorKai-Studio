use std::fmt::Write;

use crate::ir::{PathCmd, VectorDoc, VectorShape};
use crate::layers::{build_layers, LayerMode};
use crate::primitives::{detect_primitive, DetectedPrimitive};

#[derive(Debug, Clone, Copy)]
pub struct SvgOptions {
    pub precision: usize,
    pub layer_mode: LayerMode,
    /// Umbral OKLab para agrupar colores parecidos en la misma capa (solo modo Color).
    pub layer_color_threshold: f64,
    /// Agrega micro-stroke (0.35 px) del mismo color en modo Mosaic; desactivado en Stacked.
    pub anti_seam_stroke: bool,
    /// Detecta y emite primitivas `<circle>` / `<ellipse>` cuando el ajuste es exacto.
    pub detect_primitives: bool,
}

impl Default for SvgOptions {
    fn default() -> Self {
        Self {
            precision: 2,
            layer_mode: LayerMode::Color,
            layer_color_threshold: 0.055,
            anti_seam_stroke: true,
            detect_primitives: true,
        }
    }
}

pub fn write_svg(doc: &VectorDoc, opts: SvgOptions) -> String {
    let layers = build_layers(doc, opts.layer_mode, opts.layer_color_threshold);
    write_svg_with_layers(doc, opts, &layers)
}

/// Serializa usando exactamente las mismas capas que presenta la CLI.
pub fn write_svg_with_layers(
    doc: &VectorDoc,
    opts: SvgOptions,
    layers: &[crate::LayerGroup],
) -> String {
    let mut out = String::with_capacity(doc.shapes.len() * 140 + 512);

    if opts.layer_mode == LayerMode::Flat || layers.is_empty() {
        let _ = writeln!(
            out,
            "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {} {}\" width=\"{}\" height=\"{}\">",
            doc.width, doc.height, doc.width, doc.height
        );
        for shape in &doc.shapes {
            write_shape(
                &mut out,
                shape,
                opts.precision,
                opts.anti_seam_stroke,
                opts.detect_primitives,
                "  ",
            );
        }
        out.push_str("</svg>\n");
        return out;
    }

    let _ = writeln!(
        out,
        "<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:inkscape=\"http://www.inkscape.org/namespaces/inkscape\" viewBox=\"0 0 {} {}\" width=\"{}\" height=\"{}\">",
        doc.width, doc.height, doc.width, doc.height
    );

    for layer in layers {
        let _ = writeln!(
            out,
            "  <g id=\"{}\" inkscape:groupmode=\"layer\" inkscape:label=\"{}\" data-color=\"{}\" data-role=\"{}\" data-shapes=\"{}\">",
            layer.id,
            escape_xml(&layer.label),
            layer.color.to_hex(),
            if layer.is_background { "fondo" } else { "contenido" },
            layer.shape_indices.len()
        );
        for &sidx in &layer.shape_indices {
            write_shape(
                &mut out,
                &doc.shapes[sidx],
                opts.precision,
                opts.anti_seam_stroke,
                opts.detect_primitives,
                "    ",
            );
        }
        out.push_str("  </g>\n");
    }

    out.push_str("</svg>\n");
    out
}

fn write_shape(
    out: &mut String,
    shape: &VectorShape,
    precision: usize,
    anti_seam_stroke: bool,
    emit_primitives: bool,
    indent: &str,
) {
    let hex = shape.color.to_hex();
    if emit_primitives {
        if let Some(prim) = detect_primitive(shape) {
            let stroke_attr = if anti_seam_stroke {
                format!(" stroke=\"{}\" stroke-width=\"0.35\"", hex)
            } else {
                String::new()
            };
            match prim {
                DetectedPrimitive::Circle { cx, cy, r } => {
                    let _ = writeln!(
                        out,
                        "{}<circle cx=\"{}\" cy=\"{}\" r=\"{}\" fill=\"{}\"{}/>",
                        indent,
                        fmt_num(cx, precision),
                        fmt_num(cy, precision),
                        fmt_num(r, precision),
                        hex,
                        stroke_attr
                    );
                    return;
                }
                DetectedPrimitive::Ellipse {
                    cx,
                    cy,
                    rx,
                    ry,
                    angle_deg,
                } => {
                    let transform = if angle_deg.abs() > 0.5 {
                        format!(
                            " transform=\"rotate({} {} {})\"",
                            fmt_num(angle_deg, 1),
                            fmt_num(cx, precision),
                            fmt_num(cy, precision)
                        )
                    } else {
                        String::new()
                    };
                    let _ = writeln!(
                        out,
                        "{}<ellipse cx=\"{}\" cy=\"{}\" rx=\"{}\" ry=\"{}\" fill=\"{}\"{}{}/>",
                        indent,
                        fmt_num(cx, precision),
                        fmt_num(cy, precision),
                        fmt_num(rx, precision),
                        fmt_num(ry, precision),
                        hex,
                        stroke_attr,
                        transform
                    );
                    return;
                }
            }
        }
    }

    let d = path_data(shape, precision);
    if !d.is_empty() {
        if anti_seam_stroke {
            let _ = writeln!(
                out,
                "{}<path fill=\"{}\" stroke=\"{}\" stroke-width=\"0.35\" stroke-linejoin=\"round\" fill-rule=\"evenodd\" d=\"{}\"/>",
                indent,
                hex,
                hex,
                d
            );
        } else {
            let _ = writeln!(
                out,
                "{}<path fill=\"{}\" fill-rule=\"evenodd\" d=\"{}\"/>",
                indent, hex, d
            );
        }
    }
}

fn escape_xml(s: &str) -> String {
    s.replace('&', "&amp;")
        .replace('"', "&quot;")
        .replace('\'', "&apos;")
        .replace('<', "&lt;")
        .replace('>', "&gt;")
}

fn fmt_num(v: f64, precision: usize) -> String {
    if precision == 0 {
        return format!("{:.0}", v);
    }
    let s = format!("{:.*}", precision, v);
    let trimmed = s.trim_end_matches('0').trim_end_matches('.');
    if trimmed == "-0" || trimmed.is_empty() {
        "0".to_string()
    } else {
        trimmed.to_string()
    }
}

pub(crate) fn path_data(shape: &VectorShape, precision: usize) -> String {
    let mut d = String::new();
    for sp in &shape.subpaths {
        for cmd in sp {
            match *cmd {
                PathCmd::MoveTo(p) => {
                    let _ = write!(
                        d,
                        "M{} {}",
                        fmt_num(p.x, precision),
                        fmt_num(p.y, precision)
                    );
                }
                PathCmd::LineTo(p) => {
                    let _ = write!(
                        d,
                        "L{} {}",
                        fmt_num(p.x, precision),
                        fmt_num(p.y, precision)
                    );
                }
                PathCmd::CubicTo(c1, c2, p) => {
                    let _ = write!(
                        d,
                        "C{} {} {} {} {} {}",
                        fmt_num(c1.x, precision),
                        fmt_num(c1.y, precision),
                        fmt_num(c2.x, precision),
                        fmt_num(c2.y, precision),
                        fmt_num(p.x, precision),
                        fmt_num(p.y, precision),
                    );
                }
                PathCmd::Close => {
                    d.push('Z');
                }
            }
        }
    }
    d
}
