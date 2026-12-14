//! Detección automática de primitivas geométricas (`<circle>` y `<ellipse>`)
//! mediante centroide + momentos de covarianza 2×2 (PCA) sobre contornos cerrados.
//!
//! Cuando una forma cerrada simple (ej. ojo, mejilla, botón, punto) se ajusta a una
//! elipse/círculo con error radial normalizado bajo, se emite la etiqueta geométrica
//! exacta en lugar de decenas de nodos Bézier.

use crate::ir::{PathCmd, VectorShape};

#[derive(Debug, Clone, Copy)]
pub enum DetectedPrimitive {
    Circle {
        cx: f64,
        cy: f64,
        r: f64,
    },
    Ellipse {
        cx: f64,
        cy: f64,
        rx: f64,
        ry: f64,
        angle_deg: f64,
    },
}

/// Intenta ajustar una forma cerrada de 1 solo contorno a un círculo o elipse.
/// Devuelve `None` si tiene varios subpaths (huecos), pocos puntos o error alto.
pub fn detect_primitive(shape: &VectorShape) -> Option<DetectedPrimitive> {
    if shape.subpaths.len() != 1 {
        return None;
    }
    let sp = &shape.subpaths[0];
    let mut pts = Vec::with_capacity(sp.len() * 2);
    for cmd in sp {
        match *cmd {
            PathCmd::MoveTo(p) | PathCmd::LineTo(p) => pts.push(p),
            PathCmd::CubicTo(_, _, p) => pts.push(p),
            PathCmd::Close => {}
        }
    }
    // Quitar punto de cierre duplicado si coincide con el inicio.
    if pts.len() >= 2 && pts.first().unwrap().dist_sq(*pts.last().unwrap()) < 1e-4 {
        pts.pop();
    }
    if pts.len() < 12 {
        return None;
    }

    // Centroide
    let inv_n = 1.0 / (pts.len() as f64);
    let mut cx = 0.0;
    let mut cy = 0.0;
    for p in &pts {
        cx += p.x;
        cy += p.y;
    }
    cx *= inv_n;
    cy *= inv_n;

    // Matriz de covarianza 2×2
    let mut cxx = 0.0;
    let mut cyy = 0.0;
    let mut cxy = 0.0;
    for p in &pts {
        let dx = p.x - cx;
        let dy = p.y - cy;
        cxx += dx * dx;
        cyy += dy * dy;
        cxy += dx * dy;
    }
    cxx *= inv_n;
    cyy *= inv_n;
    cxy *= inv_n;

    // Autovalores y orientación principal de la elipse.
    let diff = cxx - cyy;
    let disc = (diff * diff + 4.0 * cxy * cxy).sqrt();
    let eig1 = 0.5 * (cxx + cyy + disc);
    let eig2 = 0.5 * (cxx + cyy - disc);
    if eig2 <= 0.5 {
        return None;
    }

    // Para puntos uniformes en el contorno de una elipse: var = r² / 2 => r = sqrt(2 * eigenvalue).
    let rx = (2.0 * eig1).sqrt();
    let ry = (2.0 * eig2).sqrt();
    if rx < 2.0 || ry < 2.0 {
        return None;
    }

    let angle_rad = 0.5 * (2.0 * cxy).atan2(diff);
    let cos_a = angle_rad.cos();
    let sin_a = angle_rad.sin();

    // Error RMS normalizado respecto a la ecuación de la elipse: (x'/rx)² + (y'/ry)² == 1.
    let mut sum_err_sq = 0.0;
    let mut max_err = 0.0f64;
    for p in &pts {
        let dx = p.x - cx;
        let dy = p.y - cy;
        let lx = dx * cos_a + dy * sin_a;
        let ly = -dx * sin_a + dy * cos_a;
        let norm_r = ((lx / rx).powi(2) + (ly / ry).powi(2)).sqrt();
        let err = (norm_r - 1.0).abs();
        sum_err_sq += err * err;
        if err > max_err {
            max_err = err;
        }
    }
    let rms_err = (sum_err_sq * inv_n).sqrt();

    if rms_err > 0.042 || max_err > 0.11 {
        return None;
    }

    // Si los semiejes difieren menos de 5%, emitir `<circle>` perfecto.
    if ((rx - ry).abs() / rx.max(ry)) < 0.05 {
        let r = 0.5 * (rx + ry);
        Some(DetectedPrimitive::Circle { cx, cy, r })
    } else {
        Some(DetectedPrimitive::Ellipse {
            cx,
            cy,
            rx,
            ry,
            angle_deg: angle_rad.to_degrees(),
        })
    }
}
