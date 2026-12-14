use super::{Region, P};

pub(super) enum Geometry {
    Circle(P, f64),
    Rect,
    Polygon(Vec<P>),
    Contour,
}

pub(super) fn detect(r: &Region) -> Geometry {
    let center = r.center();
    let rad = r.radii();
    if rad.x.min(rad.y) < 3. || r.edge.len() < 10 || r.edge.len() >= 8192 {
        return Geometry::Contour;
    }
    if r.count as f64 / (4. * rad.x * rad.y) > 0.995 {
        return Geometry::Rect;
    }
    let radius = (r.count as f64 / std::f64::consts::PI).sqrt();
    let boundary = |p: P| (p.x - center.x).hypot(p.y - center.y);
    let centroid = P::new(
        r.sum[0] as f64 / r.count as f64 + 0.5,
        r.sum[1] as f64 / r.count as f64 + 0.5,
    );
    if (rad.x - rad.y).abs() <= 0.75
        && r.edge
            .iter()
            .all(|&p| ((p.x - centroid.x).hypot(p.y - centroid.y) - radius).abs() < 1.45)
    {
        return Geometry::Circle(centroid, radius);
    }
    if let Some(corners) = triangle(r, centroid) {
        return Geometry::Polygon(corners.to_vec());
    }
    for sides in [4usize, 6] {
        let n = sides as f64;
        let angle = std::f64::consts::TAU / n;
        let radius = (2. * r.count as f64 / (n * angle.sin())).sqrt();
        if radius < 8. {
            continue;
        }
        let mut vx = 0.;
        let mut vy = 0.;
        for &p in &r.edge {
            let len = boundary(p);
            if len < radius * 0.92 {
                continue;
            }
            let a = n * (p.y - center.y).atan2(p.x - center.x);
            vx += a.cos();
            vy += a.sin();
        }
        if vx.hypot(vy) < 2. {
            continue;
        }
        let phase = vy.atan2(vx) / n;
        let at = |k: usize| {
            let a = phase + angle * k as f64;
            P::new(center.x + radius * a.cos(), center.y + radius * a.sin())
        };
        let apothem = radius * (angle * 0.5).cos();
        let mut err = 0.;
        let mut worst = 0.0_f64;
        for &p in &r.edge {
            let a = (p.y - center.y).atan2(p.x - center.x) - phase;
            let side = a.rem_euclid(angle) - 0.5 * angle;
            let gap = apothem - boundary(p) * side.cos();
            worst = worst.max(gap.abs());
            err += (gap - 0.45).powi(2);
        }
        if worst < 1.65 && (err / r.edge.len() as f64).sqrt() < 0.53 {
            return Geometry::Polygon((0..sides).map(at).collect());
        }
    }
    Geometry::Contour
}

// El recorte de un lado suavizado puede cambiar el ancho medido en un
// píxel. Confirmar la igualdad por cobertura antes de regularizar la figura.
pub(super) fn is_square(
    r: &Region,
    img: &crate::ColorImage,
    backdrop: Option<crate::Color>,
) -> bool {
    let rad = r.radii();
    if rad.x == rad.y {
        return true;
    }
    if (rad.x - rad.y).abs() > 0.5 || rad.x.min(rad.y) < 4. {
        return false;
    }
    let center = r.center();
    let measure = |axis: usize| -> Option<f64> {
        let sample = |v: u32| {
            if axis == 0 {
                img.get_pixel(v, center.y as u32)
            } else {
                img.get_pixel(center.x as u32, v)
            }
        };
        let lo = r.lo[axis];
        let hi = r.hi[axis];
        if lo == 0 || hi >= [img.width, img.height][axis] {
            return None;
        }
        let mut span = (hi - lo - 2) as f64;
        for (outside, edge, inside) in [(lo - 1, lo, lo + 1), (hi, hi - 1, hi - 2)] {
            for q in [outside, edge] {
                let c = sample(q);
                span += if let Some(bg) = backdrop {
                    crate::colorfit::blend(bg, sample(inside), c, 10.)?
                } else {
                    c.a as f64 / 255.
                };
            }
        }
        Some(span)
    };
    matches!((measure(0),measure(1)), (Some(a),Some(b)) if (a-b).abs()<=0.35)
}

fn cross(a: P, b: P, c: P) -> f64 {
    (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)
}

// Tres esquinas iniciales sin suponer lados iguales ni orden en los píxeles.
// La distancia máxima a la base permite descartar pronto regiones que no son triángulos.
fn triangle(r: &Region, centroid: P) -> Option<[P; 3]> {
    let span = r.radii();
    if r.count < 100 || (r.count as f64) > 2.18 * span.x * span.y {
        return None;
    }
    let far = |p: P| {
        r.edge
            .iter()
            .copied()
            .max_by(|a, b| p.dist_sq(*a).total_cmp(&p.dist_sq(*b)))
            .unwrap()
    };
    let a = far(centroid);
    let b = far(a);
    let c = r
        .edge
        .iter()
        .copied()
        .max_by(|p, q| cross(a, b, *p).abs().total_cmp(&cross(a, b, *q).abs()))?;
    let mut points = if cross(a, b, c) > 0. {
        [a, b, c]
    } else {
        [a, c, b]
    };
    let area = r.count as f64;
    if cross(a, b, c).abs() < 1.44 * area {
        return None;
    }
    // Estimar cada arista por mínimos cuadrados ortogonales, evitando los extremos
    // que pueden haberse truncado durante la segmentación de la imagen.
    for _ in 0..2 {
        let mut lines = [(0., 0., 0.); 3];
        for i in 0..3 {
            let a = points[i];
            let b = points[(i + 1) % 3];
            let length = a.dist_sq(b).sqrt();
            if length < 10. {
                return None;
            }
            let mut count = 0.;
            let (mut x, mut y, mut xx, mut xy, mut yy) = (0., 0., 0., 0., 0.);
            for &p in &r.edge {
                let dx = p.x - a.x;
                let dy = p.y - a.y;
                let t = (dx * (b.x - a.x) + dy * (b.y - a.y)) / (length * length);
                if !(0.10..=0.90).contains(&t) || cross(a, b, p).abs() > 2.1 * length {
                    continue;
                }
                count += 1.;
                x += dx;
                y += dy;
                xx += dx * dx;
                xy += dx * dy;
                yy += dy * dy;
            }
            if count < 6. || count < length * 0.42 {
                return None;
            }
            x /= count;
            y /= count;
            let angle = 0.5 * (2. * (xy - count * x * y)).atan2(xx - yy - count * (x * x - y * y));
            let (sin, cos) = angle.sin_cos();
            let sign = if (b.x - a.x) * cos + (b.y - a.y) * sin < 0. {
                -1.
            } else {
                1.
            };
            let (nx, ny) = (-sign * sin, sign * cos);
            // La banda de borde está compuesta por centros de píxeles interiores.
            let offset = 0.5 * nx.abs().max(ny.abs());
            lines[i] = (nx, ny, nx * (x + a.x) + ny * (y + a.y) - offset);
        }
        for i in 0..3 {
            let (u, v, d) = lines[(i + 2) % 3];
            let (x, y, e) = lines[i];
            let det = u * y - x * v;
            if det < 0.22 {
                return None;
            }
            points[i] = P::new((d * y - v * e) / det, (u * e - d * x) / det);
        }
    }
    let [a, b, c] = points;
    if (cross(a, b, c) / 2. - area).abs() > area * 0.045 {
        return None;
    }
    let mut error = 0.;
    let sides = [(a, b), (b, c), (c, a)].map(|(p, q)| (p, q, p.dist_sq(q).sqrt()));
    for &p in &r.edge {
        let gap = sides
            .iter()
            .map(|&(a, b, len)| cross(a, b, p) / len)
            .fold(f64::INFINITY, f64::min);
        if !(-0.90..=1.75).contains(&gap) {
            return None;
        }
        error += (gap - 0.45).powi(2);
    }
    if error > 0.22 * r.edge.len() as f64 {
        return None;
    }
    Some(points)
}
