// Descriptores geométricos comunes al entrenador y al motor. Unidades: píxeles.
use crate::ir::PointF64;

pub const DIM: usize = 7;
pub fn features(points: &[PointF64]) -> Option<[f64; DIM]> {
    if points.len() < 24 {
        return None;
    }
    let a = points[0];
    let b = *points.last()?;
    let length = a.dist_sq(b).sqrt();
    if !(24.0..=4096.0).contains(&length) {
        return None;
    }
    let ux = (b.x - a.x) / length;
    let uy = (b.y - a.y) / length;
    let mut bins = [(0., 0., 0.); 8];
    let (mut sum_x, mut sum_y, mut xx, mut xy, mut yy) = (0., 0., 0., 0., 0.);
    let mut variation = 0.;
    let mut prev = 0.;
    let mut last = 0.;
    let mut max: f64 = 0.;
    for p in points {
        let x = (p.x - a.x) * ux + (p.y - a.y) * uy;
        let y = (p.y - a.y) * ux - (p.x - a.x) * uy;
        // Excluir retrocesos, huecos de muestreo y desviaciones grandes.
        if x < last - 0.05 || x > last + 2.1 || y.abs() > 1.35 {
            return None;
        }
        last = x;
        let t = x / length - 0.5;
        sum_x += t;
        sum_y += y;
        xx += t * t;
        xy += t * y;
        yy += y * y;
        max = max.max(y.abs());
        variation += (y - prev).abs();
        prev = y;
        let j = (((t + 0.5) * 8.) as usize).min(7);
        bins[j].0 += t;
        bins[j].1 += y;
        bins[j].2 += 1.;
    }
    let n = points.len() as f64;
    let slope = (xy - sum_x * sum_y / n) / (xx - sum_x * sum_x / n);
    let base = (sum_y - slope * sum_x) / n;
    let noise = ((yy - base * sum_y - slope * xy) / n).max(0.).sqrt();
    let mut peak: f64 = 0.;
    let mut rms = 0.;
    for (x, y, count) in bins {
        if count == 0. {
            return None;
        }
        let offset = (y - slope * x) / count - base;
        peak = peak.max(offset.abs());
        rms += offset * offset;
    }
    Some([
        max,
        noise,
        peak,
        (rms / 8.).sqrt(),
        variation / n,
        ux.abs().min(uy.abs()),
        length,
    ])
}
