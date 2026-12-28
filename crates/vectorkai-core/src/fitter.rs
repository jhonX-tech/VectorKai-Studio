use crate::ir::{FittedGeom, PointF64, PointI32};

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum FitMode {
    Pixel,
    Polygon,
    Spline,
}

#[derive(Debug, Clone, Copy)]
pub struct FitOptions {
    pub mode: FitMode,
    /// Tolerancia de simplificación Douglas-Peucker (px).
    pub epsilon: f64,
    /// Iteraciones de suavizado Chaikin (solo para modo Spline).
    pub smooth_iterations: usize,
    /// Ángulo mínimo en grados para preservar esquinas (solo Spline).
    pub corner_threshold_deg: f64,
}

impl Default for FitOptions {
    fn default() -> Self {
        Self {
            mode: FitMode::Spline,
            epsilon: 0.75,
            smooth_iterations: 2,
            corner_threshold_deg: 60.0,
        }
    }
}

pub fn fit_segment(points: &[PointI32], is_ring: bool, opts: FitOptions) -> FittedGeom {
    let fpts: Vec<PointF64> = points
        .iter()
        .map(|p| PointF64::new(p.x as f64, p.y as f64))
        .collect();
    fit_segment_f64(&fpts, is_ring, opts)
}

/// Ajusta curvas directamente sobre coordenadas sub-píxel `PointF64`.
pub fn fit_segment_f64(fpts: &[PointF64], is_ring: bool, opts: FitOptions) -> FittedGeom {
    if fpts.len() <= 2 {
        return FittedGeom::Polyline(fpts.to_vec());
    }

    // Tolerancia adaptativa: segmentos cortos (texto, ojos, líneas finas) conservan mucho más detalle.
    let adaptive_eps = if fpts.len() <= 14 {
        opts.epsilon * 0.30
    } else if fpts.len() <= 32 {
        opts.epsilon * 0.55
    } else {
        opts.epsilon
    };

    match opts.mode {
        FitMode::Pixel => {
            // Quitar solo vértices colineales, sin alterar la silueta ni los extremos.
            let mut pts = vec![fpts[0]];
            for v in fpts.windows(3) {
                if !(v[0].x == v[1].x && v[1].x == v[2].x || v[0].y == v[1].y && v[1].y == v[2].y) {
                    pts.push(v[1]);
                }
            }
            pts.push(fpts[fpts.len() - 1]);
            FittedGeom::Polyline(pts)
        }
        FitMode::Polygon => {
            let simp = douglas_peucker(fpts, adaptive_eps.max(0.0));
            FittedGeom::Polyline(simp)
        }
        FitMode::Spline => {
            let corner = opts.corner_threshold_deg.max(92.0);
            let mut keep =
                simplification_mask(fpts, (adaptive_eps * 0.72).max(0.0), opts.epsilon >= 0.75);
            if opts.smooth_iterations > 0 && adaptive_eps > 0.0 {
                restore_bends(fpts, &mut keep, is_ring, corner);
            }
            let mut pts = if opts.epsilon >= 0.75 && fpts.len() >= 33 {
                align_lines(fpts, &keep, is_ring)
            } else {
                selected_points(fpts, keep)
            };
            if pts.len() <= 2 {
                return FittedGeom::Polyline(pts);
            }
            let mut budget = (adaptive_eps * 0.55).clamp(0.15, 0.70);
            for _ in 0..opts.smooth_iterations {
                pts = smooth_chaikin_pinned(&pts, is_ring, corner, budget);
                budget *= 0.5;
            }
            // Poda final conservadora: quita nodos redundantes sin derretir detalles pequeños.
            let prune_eps = (adaptive_eps * 0.25).max(0.12);
            pts = douglas_peucker(&pts, prune_eps);
            if pts.len() <= 2 {
                return FittedGeom::Polyline(pts);
            }
            let curves = bounded_beziers(&pts, is_ring, corner);
            FittedGeom::Beziers(curves)
        }
    }
}

/// Simplificación Douglas-Peucker manteniendo extremos exactamente fijos.
fn douglas_peucker(pts: &[PointF64], eps: f64) -> Vec<PointF64> {
    selected_points(pts, simplification_mask(pts, eps, false))
}

fn simplification_mask(pts: &[PointF64], eps: f64, recognize_lines: bool) -> Vec<bool> {
    if pts.len() <= 2 || eps <= 0.0 {
        return vec![true; pts.len()];
    }
    let eps_sq = eps * eps;
    let mut keep = vec![false; pts.len()];
    keep[0] = true;
    keep[pts.len() - 1] = true;

    let mut stack = vec![(0usize, pts.len() - 1)];
    while let Some((start, end)) = stack.pop() {
        if end <= start + 1 {
            continue;
        }
        let a = pts[start];
        let b = pts[end];
        let mut max_d = -1.0;
        let mut max_i = start;
        for (i, &pt) in pts.iter().enumerate().take(end).skip(start + 1) {
            let d = point_to_segment_dist_sq(pt, a, b);
            if d > max_d {
                max_d = d;
                max_i = i;
            }
        }
        // Clasifica exclusivamente la primera pasada spline. Mantiene el presupuesto
        // de detalle en trazos cortos y deja curvas ambiguas al ajuste original.
        if recognize_lines
            && end - start >= 32
            && max_d > eps_sq
            && max_d <= (eps * (1.4 / 0.72)).min(1.35).powi(2)
            && crate::line_features::features(&pts[start..=end])
                .is_some_and(|x| crate::line_model::straight(&x))
        {
            continue;
        }
        if max_d > eps_sq {
            keep[max_i] = true;
            stack.push((start, max_i));
            stack.push((max_i, end));
        }
    }

    keep
}

// La cuerda entre dos píxeles de borde puede quedar sesgada hacia un lado.
// Ajuste ortogonal acotado de los extremos internos. Las uniones entre regiones
// permanecen fijas y el cierre de un anillo se actualiza en ambos extremos.
fn align_lines(raw: &[PointF64], keep: &[bool], ring: bool) -> Vec<PointF64> {
    let ids: Vec<_> = keep
        .iter()
        .enumerate()
        .filter_map(|(i, k)| k.then_some(i))
        .collect();
    let mut out: Vec<_> = ids.iter().map(|&i| raw[i]).collect();
    let last = out.len() - 1;
    if last < 2 {
        return out;
    }
    let closed = ring && out[0] == out[last];
    let mut shift = vec![(0., 0., 0u8); out.len()];
    for (j, pair) in ids.windows(2).enumerate() {
        if pair[1] - pair[0] < 32 {
            continue;
        }
        let pts = &raw[pair[0]..=pair[1]];
        let Some(x) = crate::line_features::features(pts) else {
            continue;
        };
        if x[0] < 0.54 || !crate::line_model::straight(&x) {
            continue;
        }
        let a = pts[0];
        let b = pts[pts.len() - 1];
        let dx = (b.x - a.x) / x[6];
        let dy = (b.y - a.y) / x[6];
        let (mut sx, mut sy, mut xx, mut xy) = (0., 0., 0., 0.);
        for p in pts {
            let along = ((p.x - a.x) * dx + (p.y - a.y) * dy) / x[6] - 0.5;
            let d = (p.y - a.y) * dx - (p.x - a.x) * dy;
            sx += along;
            sy += d;
            xx += along * along;
            xy += along * d;
        }
        let n = pts.len() as f64;
        let slope = (xy - sx * sy / n) / (xx - sx * sx / n);
        let base = (sy - slope * sx) / n;
        for (mut k, offset) in [(j, base - 0.5 * slope), (j + 1, base + 0.5 * slope)] {
            if !closed && (k == 0 || k == last) {
                continue;
            }
            if k == last {
                k = 0;
            }
            let delta = offset.clamp(-0.75, 0.75);
            shift[k].0 -= dy * delta;
            shift[k].1 += dx * delta;
            shift[k].2 += 1;
        }
    }
    for (p, (dx, dy, count)) in out.iter_mut().zip(shift) {
        if count > 0 {
            p.x += dx / f64::from(count);
            p.y += dy / f64::from(count);
        }
    }
    if closed {
        out[last] = out[0];
    }
    out
}

fn selected_points(pts: &[PointF64], keep: Vec<bool>) -> Vec<PointF64> {
    pts.iter()
        .zip(keep)
        .filter_map(|(&p, k)| k.then_some(p))
        .collect()
}

/// Dos cuerdas largas pueden hacer que un arco corto parezca una esquina
/// obtusa. Si las muestras originales giran de forma gradual, recuperar la
/// zona del giro y dejar que la poda final elimine los puntos redundantes.
fn restore_bends(raw: &[PointF64], keep: &mut [bool], ring: bool, corner_deg: f64) {
    const RADIUS: usize = 5;
    let last = raw.len() - 1;
    if last < 2 * RADIUS {
        return;
    }
    let cos_thresh = corner_deg.to_radians().cos();
    // En un anillo, el primer y el último punto son el mismo.
    let mut prev = if ring {
        keep[..last].iter().rposition(|&k| k).unwrap_or(0)
    } else {
        0
    };
    let mut cur = 0;
    let mut bends = Vec::new();
    for (next, &selected) in keep.iter().enumerate().skip(1) {
        if !selected {
            continue;
        }
        let left = if ring && cur == 0 { last } else { cur };
        if left - prev >= RADIUS
            && next - cur >= RADIUS
            && corner_kind(raw[prev], raw[cur], raw[next], cos_thresh) == Corner::Wide
        {
            let samples = [
                raw[left - 2],
                raw[left - 1],
                raw[cur],
                raw[cur + 1],
                raw[cur + 2],
            ];
            let sign = turn(raw[prev], raw[cur], raw[next]).0.signum();
            if samples.windows(3).all(|w| {
                let (cross, dot) = turn(w[0], w[1], w[2]);
                // Tres giros consecutivos del mismo signo, de unos 5° a 45°.
                // Rechaza escaleras, rectas y cambios bruscos de dirección.
                sign * cross > 0.0875 * dot && sign * cross < dot
            }) {
                bends.push((left, cur));
            }
        }
        prev = cur;
        cur = next;
    }
    // Decidir todos los giros sobre la misma simplificación, sin depender del sentido.
    for (left, cur) in bends {
        keep[left - RADIUS..left].fill(true);
        keep[cur + 1..=cur + RADIUS].fill(true);
    }
}

/// Productos cruzado y escalar de los dos vectores orientados del recorrido.
fn turn(a: PointF64, b: PointF64, c: PointF64) -> (f64, f64) {
    let (ux, uy) = (b.x - a.x, b.y - a.y);
    let (vx, vy) = (c.x - b.x, c.y - b.y);
    (ux * vy - uy * vx, ux * vx + uy * vy)
}

#[inline]
fn point_to_segment_dist_sq(p: PointF64, a: PointF64, b: PointF64) -> f64 {
    let vx = b.x - a.x;
    let vy = b.y - a.y;
    let len_sq = vx * vx + vy * vy;
    if len_sq < 1e-12 {
        return p.dist_sq(a);
    }
    let t = (((p.x - a.x) * vx + (p.y - a.y) * vy) / len_sq).clamp(0.0, 1.0);
    let proj = PointF64::new(a.x + t * vx, a.y + t * vy);
    p.dist_sq(proj)
}

/// En una curva de radio grande, cortar siempre el 25 % de ambos lados
/// puede desplazar el borde varios píxeles. Limitar el corte según la
/// distancia del vértice original a la nueva cuerda y el lado más corto.
fn smooth_chaikin_pinned(
    pts: &[PointF64],
    is_ring: bool,
    corner_deg: f64,
    budget: f64,
) -> Vec<PointF64> {
    if pts.len() < 3 {
        return pts.to_vec();
    }
    let cos_thresh = corner_deg.to_radians().cos();
    let n = pts.len() - usize::from(is_ring);
    let mut out = Vec::with_capacity(n * 2 + 1);
    for i in 0..n {
        let cur = pts[i];
        if !is_ring && (i == 0 || i + 1 == n) {
            out.push(cur);
            continue;
        }
        let prev = pts[(i + n - 1) % n];
        let next = pts[(i + 1) % n];
        if corner_kind(prev, cur, next, cos_thresh) != Corner::Smooth {
            out.push(cur);
            continue;
        }
        let deviation = point_to_segment_dist_sq(cur, prev, next).sqrt();
        let fraction = (budget / deviation.max(1e-12)).min(0.25);
        let short = cur.dist_sq(prev).min(cur.dist_sq(next)).sqrt();
        for dst in [prev, next] {
            let ratio = fraction.min(0.55 * short / cur.dist_sq(dst).sqrt());
            out.push(PointF64::new(
                cur.x + ratio * (dst.x - cur.x),
                cur.y + ratio * (dst.y - cur.y),
            ));
        }
    }
    if is_ring {
        out.push(out[0]);
    }
    out
}

#[derive(PartialEq, Eq)]
enum Corner {
    Smooth,
    Sharp,
    Wide,
}

#[inline]
fn corner_kind(prev: PointF64, cur: PointF64, next: PointF64, cos_thresh: f64) -> Corner {
    let l1 = cur.dist_sq(prev).sqrt();
    let l2 = cur.dist_sq(next).sqrt();
    if l1 < 1e-9 || l2 < 1e-9 {
        return Corner::Sharp;
    }
    let cos_a = -turn(prev, cur, next).1 / (l1 * l2);
    if cos_a > cos_thresh {
        Corner::Sharp
    } else if l1.min(l2) >= 7.0 && cos_a > -0.60 {
        Corner::Wide
    } else {
        Corner::Smooth
    }
}

/// Direcciones locales con parametrización centrípeta. La distancia al control
/// se acota con la cuerda de ESTE tramo: un vecino largo no puede causar un
/// retroceso o un bucle al entrar en un tramo corto. En las esquinas se usan
/// tangentes independientes y se conservan exactamente los dos vértices.
fn handle(prev: PointF64, start: PointF64, end: PointF64, cos_thresh: f64) -> PointF64 {
    let chord = start.dist_sq(end).sqrt();
    let before = start.dist_sq(prev).sqrt();
    let dx = end.x - start.x;
    let dy = end.y - start.y;
    if chord < 1e-9 || before < 1e-9 || corner_kind(prev, start, end, cos_thresh) != Corner::Smooth
    {
        return PointF64::new(start.x + dx / 3.0, start.y + dy / 3.0);
    }
    let a = (chord / before).sqrt();
    let tx = (start.x - prev.x) * a + dx / a;
    let ty = (start.y - prev.y) * a + dy / a;
    let length = (tx * tx + ty * ty).sqrt();
    let scale = (chord / 3.0).min(before * 0.65) / length.max(1e-12);
    PointF64::new(start.x + scale * tx, start.y + scale * ty)
}

fn bounded_beziers(pts: &[PointF64], is_ring: bool, corner_deg: f64) -> Vec<[PointF64; 4]> {
    let n = pts.len();
    if n < 2 {
        return Vec::new();
    }
    let mut curves = Vec::with_capacity(n - 1);
    let last_seg = n - 1;
    let cos_thresh = corner_deg.to_radians().cos();
    let ring_len = if is_ring && n > 2 { n - 1 } else { 0 };

    for i in 0..last_seg {
        let p1 = pts[i];
        let p2 = pts[i + 1];
        let p0 = if ring_len > 0 {
            pts[(i + ring_len - 1) % ring_len]
        } else if i == 0 {
            p1
        } else {
            pts[i - 1]
        };
        let p3 = if ring_len > 0 {
            pts[(i + 2) % ring_len]
        } else if i + 2 >= n {
            p2
        } else {
            pts[i + 2]
        };

        let c1 = handle(p0, p1, p2, cos_thresh);
        let c2 = handle(p3, p2, p1, cos_thresh);
        curves.push([p1, c1, c2, p2]);
    }
    curves
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn learned_staircase_is_compact_and_endpoints_stay_pinned() {
        let mut recognized = 0;
        for slope in [0.127_f64, 0.261, 0.377, 0.549, 0.711, 0.839] {
            let mut p = Vec::new();
            let mut prev = 0.;
            for i in 0..=180 {
                let x = i as f64;
                let y = (x * slope + 0.22).round();
                if y != prev {
                    p.push(PointF64::new(x, prev));
                }
                p.push(PointF64::new(x, y));
                prev = y;
            }
            if let FittedGeom::Polyline(out) = fit_segment_f64(&p, false, FitOptions::default()) {
                assert_eq!(out[0], p[0]);
                assert_eq!(out.last(), p.last());
                if out.len() == 2 {
                    recognized += 1;
                }
            }
        }
        assert!(recognized >= 3, "recognized {recognized}");
    }

    #[test]
    fn line_model_does_not_flatten_arch_or_backtrack() {
        let mut points: Vec<_> = (0..=128)
            .map(|i| {
                let x = i as f64;
                PointF64::new(x, (x / 128. * std::f64::consts::PI).sin() * 3.)
            })
            .collect();
        assert!(crate::line_features::features(&points).is_none());
        assert!(matches!(
            fit_segment_f64(&points, false, FitOptions::default()),
            FittedGeom::Beziers(_)
        ));
        points[50].x = 42.;
        assert!(crate::line_features::features(&points).is_none());
    }

    // Dos lados de la misma inclinación, con y sin transición parabólica.
    fn peak(rounded: bool) -> Vec<PointF64> {
        (-18..=18)
            .map(|i| {
                let x = f64::from(i);
                let y = if !rounded {
                    0.66 * x.abs()
                } else if x.abs() < 1.5 {
                    0.22 * x * x
                } else {
                    0.66 * (x.abs() - 0.75)
                };
                PointF64::new(x, y)
            })
            .collect()
    }

    fn assert_continuous(a: &[PointF64; 4], b: &[PointF64; 4]) {
        assert_eq!(a[3], b[0]);
        let (cross, dot) = turn(a[2], a[3], b[1]);
        assert!(dot > 0. && cross.abs() < dot * 1e-8, "{a:?} -> {b:?}");
    }

    #[test]
    fn sampled_bend_has_continuous_tangents_and_fixed_endpoints() {
        let mut raw = peak(true);
        let opts = crate::Config::from_preset(crate::Preset::Logo).fit;
        for _ in 0..2 {
            let FittedGeom::Beziers(curves) = fit_segment_f64(&raw, false, opts) else {
                panic!()
            };
            assert_eq!(curves[0][0], raw[0]);
            assert_eq!(curves.last().unwrap()[3], raw[raw.len() - 1]);
            assert!(curves.len() > 2);
            for pair in curves.windows(2) {
                assert_continuous(&pair[0], &pair[1]);
            }
            assert!(curves.iter().any(|c| c[0].y.abs() < 0.3));
            raw.reverse();
        }
    }

    #[test]
    fn sampled_corner_and_disabled_smoothing_keep_the_vertex() {
        let mut opts = crate::Config::from_preset(crate::Preset::Logo).fit;
        for rounded in [false, true] {
            if rounded {
                opts.smooth_iterations = 0;
            }
            let raw = peak(rounded);
            let FittedGeom::Beziers(curves) = fit_segment_f64(&raw, false, opts) else {
                panic!()
            };
            assert_eq!(curves.len(), 2);
            assert_eq!(curves[0][3], raw[18]);
            assert_eq!(curves[1][0], raw[18]);
        }
    }

    #[test]
    fn rounded_peak_can_straddle_the_start_of_a_ring() {
        let mut raw = peak(true);
        raw.rotate_left(18);
        raw.push(raw[0]);
        let opts = crate::Config::from_preset(crate::Preset::Logo).fit;
        let FittedGeom::Beziers(curves) = fit_segment_f64(&raw, true, opts) else {
            panic!()
        };
        assert_continuous(curves.last().unwrap(), &curves[0]);
        assert!(curves[0][0].dist_sq(raw[0]) < 0.25);
    }

    #[test]
    fn short_arc_after_long_line_has_no_reverse_or_hook() {
        // Transición de un tramo de casi 17 px a otro de apenas 1 px.
        let pts = [
            PointF64::new(71.43, 154.68),
            PointF64::new(54.63, 154.38),
            PointF64::new(53.64, 154.89),
            PointF64::new(53.13, 156.33),
        ];
        let curves = bounded_beziers(&pts, false, 92.);
        for [a, b, c, d] in curves {
            let project = |p: PointF64| {
                ((p.x - a.x) * (d.x - a.x) + (p.y - a.y) * (d.y - a.y)) / a.dist_sq(d)
            };
            assert!(0. <= project(b) && project(b) <= project(c) && project(c) <= 1.);
        }
    }

    #[test]
    fn smoothing_preserves_long_angled_corner() {
        let points = [
            PointF64::new(0., 0.),
            PointF64::new(40., 0.),
            PointF64::new(52., 24.),
        ];
        let FittedGeom::Beziers(curves) = fit_segment_f64(&points, false, FitOptions::default())
        else {
            panic!()
        };
        assert_eq!(curves.len(), 2);
        assert_eq!(curves[0][3], points[1]);
        assert_eq!(curves[1][0], points[1]);
        assert_eq!(curves[0][2].y, 0.);
    }

    #[test]
    fn unequal_adjacent_spans_do_not_cut_deeply_into_a_contour() {
        let p = [
            PointF64::new(0., 0.),
            PointF64::new(120., 0.),
            PointF64::new(137., 9.),
        ];
        let smoothed = smooth_chaikin_pinned(&p, false, 92., 0.55);
        assert!(point_to_segment_dist_sq(p[1], smoothed[1], smoothed[2]) <= 0.55 * 0.55 + 1e-8);
    }
}
