use super::{Color, Region, P};

#[derive(Clone, Copy)]
pub(super) enum Paint {
    Solid,
    Linear(P, P, Color, Color),
    Radial(Color, Color),
    Shadow(f64),
    Advanced(Guide, Color, Option<(f64, Color)>, Color),
}

pub(super) struct Fit {
    pub mean: Color,
    pub paint: Paint,
    pub score: f64,
    pub deviation: f64,
}
fn channels(c: Color) -> [f64; 3] {
    [c.r as f64, c.g as f64, c.b as f64]
}
fn color(v: [f64; 3]) -> Color {
    let [r, g, b] = v.map(|x| x.round().clamp(0., 255.) as u8);
    Color::new(r, g, b, 255)
}
fn norm(v: [f64; 3]) -> f64 {
    v.iter().map(|x| x * x).sum()
}

pub(super) fn estimate(r: &Region) -> Fit {
    let center = r.center();
    let rad = r.radii();
    let n = r.samples.len().max(1) as f64;
    let mut mean = [0.; 3];
    let mut avg = P::new(0., 0.);
    for &(p, c) in &r.samples {
        avg.x += p.x / n;
        avg.y += p.y / n;
        for (x, u) in mean.iter_mut().zip(channels(c)) {
            *x += u / n;
        }
    }
    let mut result = Fit {
        mean: color(mean),
        paint: Paint::Solid,
        score: 0.,
        deviation: 0.,
    };
    if n < 36. || rad.x.min(rad.y) < 4. {
        return result;
    }
    let mut vx = [0.; 3];
    let mut vy = [0.; 3];
    let (mut xx, mut yy, mut xy, mut total) = (0., 0., 0., 0.);
    for &(p, c) in &r.samples {
        let (x, y) = (p.x - avg.x, p.y - avg.y);
        xx += x * x;
        yy += y * y;
        xy += x * y;
        for (k, value) in channels(c).into_iter().enumerate() {
            let d = value - mean[k];
            vx[k] += d * x;
            vy[k] += d * y;
            total += d * d;
        }
    }
    result.deviation = (total / n).sqrt();
    if result.deviation < 4. || xx * yy - xy * xy < 1e-8 {
        return result;
    }
    // El eje del canal con más variación fija la dirección de la rampa.
    let mut axis = P::new(0., 0.);
    for c in 0..3 {
        let a = P::new(vx[c] * yy - vy[c] * xy, vy[c] * xx - vx[c] * xy);
        if a.x * a.x + a.y * a.y > axis.x * axis.x + axis.y * axis.y {
            axis = a;
        }
    }
    let len = axis.x.hypot(axis.y).max(1e-10);
    axis.x /= len;
    axis.y /= len;
    let half = rad.x * axis.x.abs() + rad.y * axis.y.abs();
    for radial in [false, true] {
        if !radial && half < 1e-8 {
            continue;
        }
        let (mut t1, mut t2) = (0., 0.);
        let mut cov = [0.; 3];
        for &(p, c) in &r.samples {
            let (x, y) = (p.x - center.x, p.y - center.y);
            let t = if radial {
                (x / rad.x).hypot(y / rad.y).min(1.)
            } else {
                0.5 + 0.5 * (x * axis.x + y * axis.y) / half
            };
            t1 += t;
            t2 += t * t;
            for (k, value) in channels(c).into_iter().enumerate() {
                cov[k] += t * (value - mean[k]);
            }
        }
        let var = t2 - t1 * t1 / n;
        if var < n * 0.003 {
            continue;
        }
        let score = 1. - (1. - norm(cov) / (var * total)).max(0.).sqrt();
        if score <= result.score {
            continue;
        }
        let slope = cov.map(|v| v / var);
        if norm(slope).sqrt() < 14. {
            continue;
        }
        let start = color(std::array::from_fn(|k| mean[k] - slope[k] * t1 / n));
        let end = color(std::array::from_fn(|k| mean[k] + slope[k] * (1. - t1 / n)));
        result.score = score;
        result.paint = if radial {
            Paint::Radial(start, end)
        } else {
            let point = |s: f64| P::new(center.x + s * half * axis.x, center.y + s * half * axis.y);
            Paint::Linear(point(-1.), point(1.), start, end)
        };
    }
    // Conservar intactos los ajustes simples y los objetos planos.
    if result.score < 0.96 && result.deviation >= 8. && n >= 96. && !r.alpha_shadow {
        refine(r, &mut result);
    }
    result
}

// Guía lineal en unidades del documento o centro radial relativo a la caja.
#[derive(Clone, Copy)]
pub(super) enum Guide {
    Line(P, P),
    Center(P),
}
#[derive(Clone, Copy)]
struct Candidate {
    guide: Guide,
    knot: Option<f64>,
}
impl Candidate {
    fn coordinate(self, r: &Region, p: P) -> f64 {
        match self.guide {
            Guide::Line(a, b) => {
                let (dx, dy) = (b.x - a.x, b.y - a.y);
                ((p.x - a.x) * dx + (p.y - a.y) * dy) / (dx * dx + dy * dy)
            }
            Guide::Center(c) => {
                let rad = r.radii();
                let x = (p.x - r.lo[0] as f64) / rad.x - 2. * c.x;
                let y = (p.y - r.lo[1] as f64) / rad.y - 2. * c.y;
                (x * x + y * y).sqrt()
            }
        }
        .clamp(0., 1.)
    }
    fn weights(self, t: f64) -> [f64; 3] {
        match self.knot {
            None => [1. - t, 0., t],
            Some(k) if t <= k => [1. - t / k, t / k, 0.],
            Some(k) => [0., (1. - t) / (1. - k), (t - k) / (1. - k)],
        }
    }

    // Ajuste continuo por mínimos cuadrados. La matriz es tridiagonal
    // porque en cada tramo solo intervienen dos paradas adyacentes.
    fn fit(self, r: &Region, step: usize) -> Option<([Color; 3], f64)> {
        let mut diag = [0.; 3];
        let mut cross = [0.; 3];
        let mut rhs = [[0.; 3]; 3];
        let mut total = 0.;
        let mut count = 0.;
        for &(p, c) in r.samples.iter().step_by(step) {
            let w = self.weights(self.coordinate(r, p));
            let rgb = channels(c);
            for i in 0..3 {
                diag[i] += w[i] * w[i];
                for (v, x) in rhs[i].iter_mut().zip(rgb) {
                    *v += w[i] * x;
                }
            }
            cross[0] += w[0] * w[1];
            cross[1] += w[1] * w[2];
            cross[2] += w[0] * w[2];
            total += norm(rgb);
            count += 1.;
        }
        if diag[0].min(diag[2]) < count * 0.003 {
            return None;
        }
        let d = diag[1] - cross[0] * cross[0] / diag[0] - cross[1] * cross[1] / diag[2];
        if self.knot.is_some() && d < count * 0.012 {
            return None;
        }
        let mut values = [[0.; 3]; 3];
        for k in 0..3 {
            if self.knot.is_none() {
                let det = diag[0] * diag[2] - cross[2] * cross[2];
                if det < 1e-8 {
                    return None;
                }
                values[0][k] = (rhs[0][k] * diag[2] - cross[2] * rhs[2][k]) / det;
                values[2][k] = (rhs[2][k] * diag[0] - cross[2] * rhs[0][k]) / det;
                continue;
            }
            let middle =
                (rhs[1][k] - cross[0] * rhs[0][k] / diag[0] - cross[1] * rhs[2][k] / diag[2]) / d;
            values[0][k] = (rhs[0][k] - cross[0] * middle) / diag[0];
            values[1][k] = middle;
            values[2][k] = (rhs[2][k] - cross[1] * middle) / diag[2];
        }
        // Evaluar los colores cuantizados que realmente se van a guardar.
        let stops = values.map(color);
        let [a, b, c] = stops.map(channels);
        for k in 0..3 {
            for (i, x) in [a[k], b[k], c[k]].into_iter().enumerate() {
                total += x * (x * diag[i] - 2. * rhs[i][k]);
            }
            total += 2. * a[k] * c[k] * cross[2];
            total += 2. * b[k] * (cross[0] * a[k] + cross[1] * c[k]);
        }
        Some((stops, (total.max(0.) / count).sqrt()))
    }
}

fn refine(r: &Region, result: &mut Fit) {
    let stride = r.samples.len().div_ceil(360);
    let center = r.center();
    let rad = r.radii();
    let line = |angle: f64| {
        let (y, x) = angle.to_radians().sin_cos();
        let h = rad.x * x.abs() + rad.y * y.abs();
        Guide::Line(
            P::new(center.x - h * x, center.y - h * y),
            P::new(center.x + h * x, center.y + h * y),
        )
    };
    let mut best = None;
    let mut error = f64::INFINITY;
    let mut search = |guide: Guide, knot: Option<f64>| {
        let candidate = Candidate { guide, knot };
        if let Some((_, residual)) = candidate.fit(r, stride) {
            // Cobrar un pequeño coste por la parada adicional.
            let cost = residual + if knot.is_some() { 1.25 } else { 0. };
            if cost < error {
                error = cost;
                best = Some(candidate);
            }
        }
    };
    for i in 0..12 {
        let guide = line(15. * i as f64);
        for k in 2..=8 {
            search(guide, Some(k as f64 / 10.));
        }
    }
    for i in 0..5 {
        for j in 0..5 {
            let guide = Guide::Center(P::new(0.2 + 0.15 * i as f64, 0.2 + 0.15 * j as f64));
            search(guide, None);
            for k in [0.3, 0.5, 0.7] {
                search(guide, Some(k));
            }
        }
    }
    // Refinar centro, ángulo y posición de la parada cerca del mejor candidato.
    for (da, dc, dk) in [(4., 0.05, 0.05), (1., 0.015, 0.015), (0.25, 0.005, 0.005)] {
        let Some(base) = best else {
            return;
        };
        let mut check = |guide| {
            for k in -2..=2 {
                if base.knot.is_none() && k != 0 {
                    continue;
                }
                let knot = base.knot.map(|v| (v + k as f64 * dk).clamp(0.12, 0.88));
                let candidate = Candidate { guide, knot };
                if let Some((_, e)) = candidate.fit(r, stride) {
                    let score = e + if knot.is_some() { 1.25 } else { 0. };
                    if score < error {
                        error = score;
                        best = Some(candidate);
                    }
                }
            }
        };
        match base.guide {
            Guide::Line(a, b) => {
                let angle = (b.y - a.y).atan2(b.x - a.x).to_degrees();
                for i in -3..=3 {
                    check(line(angle + i as f64 * da));
                }
            }
            Guide::Center(c) => {
                for i in -1..=1 {
                    for j in -1..=1 {
                        check(Guide::Center(P::new(
                            c.x + i as f64 * dc,
                            c.y + j as f64 * dc,
                        )));
                    }
                }
            }
        }
    }
    let Some(best) = best else {
        return;
    };
    // Verificación con todas las muestras, incluidas las omitidas en la búsqueda.
    let Some(([a, b, c], residual)) = best.fit(r, 1) else {
        return;
    };
    // Un mínimo desplazamiento de la muestra no justifica reemplazar
    // un radial centrado, en especial si representa una sombra elíptica.
    if let Guide::Center(p) = best.guide {
        if best.knot.is_none()
            && matches!(result.paint, Paint::Radial(..))
            && (p.x - 0.5).abs().max((p.y - 0.5).abs()) < 0.035
        {
            return;
        }
    }
    let score = 1. - residual / result.deviation;
    if score >= 0.86 && score > result.score + 0.035 && residual <= 10. {
        result.score = score;
        result.paint = Paint::Advanced(best.guide, a, best.knot.map(|v| (v, b)), c);
    }
}
