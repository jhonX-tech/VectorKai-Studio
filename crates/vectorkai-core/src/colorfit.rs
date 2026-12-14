use crate::ir::{Color, LabelMap, OUTSIDE};
use crate::oklab::Oklab;

/// Cuantiza los colores de las regiones a una paleta de `max_colors` usando k-means++ determinista en OKLab.
pub fn quantize_label_map(map: &mut LabelMap, max_colors: usize) {
    fit_palette(map, max_colors, false, false);
}

pub(crate) fn fit_palette(
    map: &mut LabelMap,
    max_colors: usize,
    auto: bool,
    preserve_regions: bool,
) {
    if max_colors == 0 || map.colors.len() < 2 || (!auto && map.colors.len() <= max_colors) {
        return;
    }

    // Contar píxeles por región y ponderar FUERTE los píxeles interiores (no bordes/halos AA).
    // Así la paleta k-means++ nunca desperdicia un color en franjas de transición o "sombras" de borde.
    let w = map.width as usize;
    let h = map.height as usize;
    let mut interior_weights = vec![0u64; map.colors.len()];
    let mut total_weights = vec![0u64; map.colors.len()];
    for y in 0..h {
        for x in 0..w {
            let idx = y * w + x;
            let lbl = map.labels[idx];
            if lbl == OUTSIDE || (lbl as usize) >= total_weights.len() {
                continue;
            }
            total_weights[lbl as usize] += 1;
            let is_interior = x > 0
                && y > 0
                && x + 1 < w
                && y + 1 < h
                && map.labels[idx - 1] == lbl
                && map.labels[idx + 1] == lbl
                && map.labels[idx - w] == lbl
                && map.labels[idx + w] == lbl;
            if is_interior {
                interior_weights[lbl as usize] += 1;
            }
        }
    }
    // Si una región tiene píxeles interiores, usa solo esos como peso (anti-halo).
    // Si todas las regiones fueran finas (ej. línea de 1 px), cae a total_weights.
    let has_interior = interior_weights.iter().any(|&v| v > 0);
    let weights: Vec<u64> = if has_interior {
        interior_weights
            .iter()
            .zip(total_weights.iter())
            .map(|(&iw, &tw)| if iw > 0 { iw } else { (tw / 16).min(1) })
            .collect()
    } else {
        total_weights
    };

    let labs: Vec<Oklab> = map.colors.iter().map(|&c| Oklab::from_color(c)).collect();

    // Inicialización determinista por máximo peso y máxima distancia (farthest-point).
    let mut centers = Vec::with_capacity(max_colors.min(labs.len()));
    let first = weights
        .iter()
        .enumerate()
        .max_by_key(|(_, &w)| w)
        .map(|(i, _)| i)
        .unwrap_or(0);
    centers.push(labs[first]);

    // Basta comparar cada tono con el último centro añadido. O(k·n) en lugar de O(k²·n).
    let mut nearest = vec![f64::INFINITY; labs.len()];
    while centers.len() < max_colors {
        let newest = *centers.last().unwrap();
        let mut best_idx = 0usize;
        let mut best_score = -1.0f64;
        for (i, &lab) in labs.iter().enumerate() {
            if weights[i] == 0 {
                continue;
            }
            nearest[i] = nearest[i].min(lab.dist_sq(newest));
            // Umbral perceptual más estricto para regiones con poco apoyo interior.
            let min_dist = if weights[i] <= 2 { 0.09 } else { 0.035 };
            if auto && nearest[i] <= min_dist * min_dist {
                continue;
            }
            let score = nearest[i] * (weights[i] as f64).sqrt();
            if score > best_score {
                best_score = score;
                best_idx = i;
            }
        }
        if best_score <= 0.0 {
            break;
        }
        centers.push(labs[best_idx]);
    }

    // Iteraciones de Lloyd ponderadas por área.
    let mut assignments = vec![usize::MAX; labs.len()];
    for _ in 0..10 {
        let mut changed = false;
        for (i, &lab) in labs.iter().enumerate() {
            // Las líneas sin peso no mueven la paleta, pero sí reciben el tono más próximo.
            let mut best_c = 0usize;
            let mut best_d = f64::INFINITY;
            for (ci, &center) in centers.iter().enumerate() {
                let d = lab.dist_sq(center);
                if d < best_d {
                    best_d = d;
                    best_c = ci;
                }
            }
            if assignments[i] != best_c {
                assignments[i] = best_c;
                changed = true;
            }
        }
        if !changed {
            break;
        }

        let mut sum_l = vec![0.0; centers.len()];
        let mut sum_a = vec![0.0; centers.len()];
        let mut sum_b = vec![0.0; centers.len()];
        let mut sum_w = vec![0.0; centers.len()];
        for (i, &lab) in labs.iter().enumerate() {
            let w = weights[i] as f64;
            if w == 0.0 {
                continue;
            }
            let c = assignments[i];
            sum_l[c] += lab.l * w;
            sum_a[c] += lab.a * w;
            sum_b[c] += lab.b * w;
            sum_w[c] += w;
        }
        for c in 0..centers.len() {
            if sum_w[c] > 0.0 {
                centers[c] = Oklab {
                    l: sum_l[c] / sum_w[c],
                    a: sum_a[c] / sum_w[c],
                    b: sum_b[c] / sum_w[c],
                };
            }
        }
    }

    // Reasignar etiquetas a la paleta resultante y fusionar regiones adyacentes del mismo color.
    let palette_colors: Vec<Color> = centers.iter().map(|c| c.to_color()).collect();
    if preserve_regions {
        for (color, index) in map.colors.iter_mut().zip(assignments) {
            *color = palette_colors[index];
        }
        return;
    }
    for lbl in &mut map.labels {
        if *lbl != OUTSIDE {
            *lbl = assignments[*lbl as usize] as u32;
        }
    }
    map.colors = palette_colors;
}

/// Proyección de un píxel de cobertura sobre el eje de dos tintas.
pub(crate) fn blend(a: Color, b: Color, p: Color, noise: f64) -> Option<f64> {
    let dx = b.r as f64 - a.r as f64;
    let dy = b.g as f64 - a.g as f64;
    let dz = b.b as f64 - a.b as f64;
    let len = dx * dx + dy * dy + dz * dz;
    if len < 32.0 * 32.0 {
        return None;
    }
    let x = p.r as f64 - a.r as f64;
    let y = p.g as f64 - a.g as f64;
    let z = p.b as f64 - a.b as f64;
    let t = (x * dx + y * dy + z * dz) / len;
    let residual = (x - t * dx).powi(2) + (y - t * dy).powi(2) + (z - t * dz).powi(2);
    if (-0.10..=1.10).contains(&t) && residual <= (noise * noise).min(len * 0.045) {
        Some(t.clamp(0.0, 1.0))
    } else {
        None
    }
}

fn rgb_error(p: Color, c: Color) -> i32 {
    (p.r as i32 - c.r as i32).pow(2)
        + (p.g as i32 - c.g as i32).pow(2)
        + (p.b as i32 - c.b as i32).pow(2)
}

/// Una mezcla en el borde puede parecerse más a una tercera tinta de la
/// paleta global que a las dos que realmente hay en ese lugar. Solo corrige
/// una etiqueta con poco apoyo local cuya tinta no explique el píxel.
fn local_pair(map: &LabelMap, i: usize, p: Color) -> Option<u32> {
    let w = map.width as usize;
    let cur = map.labels[i];
    if rgb_error(p, map.colors[cur as usize]) < 22 * 22 {
        return None;
    }
    let mut counts = [0u8; 16];
    // Solo se usa con paletas pequeñas.
    if map.colors.len() > counts.len() {
        return None;
    }
    for y in 0..7 {
        let start = i - 3 * w - 3 + y * w;
        for &l in &map.labels[start..start + 7] {
            if l != OUTSIDE {
                counts[l as usize] += 1;
            }
        }
    }
    if counts[cur as usize] > 8 {
        return None;
    }
    counts[cur as usize] = 0;
    let a = (0..counts.len()).max_by_key(|&k| counts[k])?;
    if counts[a] < 12 {
        return None;
    }
    counts[a] = 0;
    let b = (0..counts.len()).max_by_key(|&k| counts[k])?;
    if counts[b] < 5 {
        return None;
    }
    let t = blend(map.colors[a], map.colors[b], p, 16.0)?;
    let replacement = if t < 0.5 { a as u32 } else { b as u32 };
    [
        i - 1,
        i + 1,
        i - w,
        i + w,
        i - w - 1,
        i - w + 1,
        i + w - 1,
        i + w + 1,
    ]
    .into_iter()
    .any(|k| map.labels[k] == replacement)
    .then_some(replacement)
}

/// Detecta transiciones de uno o dos píxeles entre dos planos sólidos. Verifica
/// la mezcla en sRGB (la habitual en rásteres) y conserva trazos de otro tono.
pub(crate) fn snap_transitions(map: &mut LabelMap, img: &crate::ColorImage) {
    let w = map.width as usize;
    let h = map.height as usize;
    if w < 7 || h < 7 || map.colors.len() < 2 {
        return;
    }
    let src = &map.labels;
    let mut changes = Vec::new();

    for y in 3..h - 3 {
        for x in 3..w - 3 {
            let i = y * w + x;
            let cur = src[i];
            if cur == OUTSIDE
                || (src[i - 1] == cur
                    && src[i + 1] == cur
                    && src[i - w] == cur
                    && src[i + w] == cur)
            {
                continue;
            }
            let p = img.get_pixel(x as u32, y as u32);
            if let Some(target) = local_pair(map, i, p) {
                changes.push((i, target));
                continue;
            }
            for step in [1, w, w - 1, w + 1] {
                let left = src[i - 2 * step];
                let right = src[i + 2 * step];
                if left == OUTSIDE
                    || right == OUTSIDE
                    || left == right
                    || src[i - 3 * step] != left
                    || src[i + 3 * step] != right
                {
                    continue;
                }
                // Al menos un vecino inmediato debe ser parte del plano.
                if src[i - step] != left && src[i + step] != right {
                    continue;
                }
                // Una verdadera región intermedia tiene continuidad en el
                // sentido de la medición. No atravesar un tercer plano o hueco.
                if src[i - step] == OUTSIDE
                    || src[i + step] == OUTSIDE
                    || (left != cur
                        && right != cur
                        && rgb_error(p, map.colors[cur as usize]) < 22 * 22
                        && (src[i - step] == cur || src[i + step] == cur))
                {
                    continue;
                }
                let Some(t) = blend(
                    map.colors[left as usize],
                    map.colors[right as usize],
                    p,
                    12.0,
                ) else {
                    continue;
                };
                let target = if t < 0.5 { left } else { right };
                if cur != target {
                    changes.push((i, target));
                }
                break;
            }
        }
    }
    for (i, label) in changes {
        map.labels[i] = label;
    }
    // Revisar los restos de un solo píxel tras resolver las franjas contiguas.
    // Conservar puntos reales y cruces si el color observado respalda la tinta.
    let mut isolated = Vec::new();
    for y in 1..h - 1 {
        for x in 1..w - 1 {
            let i = y * w + x;
            let cur = map.labels[i];
            if cur == OUTSIDE
                || [i - 1, i + 1, i - w, i + w]
                    .iter()
                    .any(|&j| map.labels[j] == cur)
            {
                continue;
            }
            let p = img.get_pixel(x as u32, y as u32);
            let dist = |idx: u32| rgb_error(p, map.colors[idx as usize]);
            if dist(cur) <= 20 * 20 {
                continue;
            }
            let around = [
                map.labels[i - 1],
                map.labels[i + 1],
                map.labels[i - w],
                map.labels[i + w],
            ];
            if let Some(best) = around
                .into_iter()
                .filter(|&v| v != OUTSIDE)
                .min_by_key(|&v| dist(v))
            {
                let is_blend = around.iter().copied().any(|other| {
                    other != OUTSIDE
                        && other != best
                        && blend(
                            map.colors[best as usize],
                            map.colors[other as usize],
                            p,
                            16.0,
                        )
                        .is_some()
                });
                if is_blend || dist(cur) * 10 > dist(best) * 11 {
                    isolated.push((i, best));
                }
            }
        }
    }
    for (i, v) in isolated {
        map.labels[i] = v;
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn two_pixel_blend_is_split_and_colored_line_survives() {
        let colors = vec![
            Color::new(0, 0, 0, 255),
            Color::new(255, 255, 255, 255),
            Color::new(72, 72, 72, 255),
            Color::new(171, 171, 171, 255),
            Color::new(0, 220, 0, 255),
        ];
        let mut labels = [0, 0, 0, 0, 2, 3, 1, 1, 1, 1].repeat(10);
        labels[54] = 4;
        let pixels = labels
            .iter()
            .flat_map(|&i| {
                let c = colors[i as usize];
                [c.r, c.g, c.b, c.a]
            })
            .collect();
        let img = crate::ColorImage::from_rgba(10, 10, pixels).unwrap();
        let mut map = LabelMap {
            width: 10,
            height: 10,
            labels,
            colors,
        };
        snap_transitions(&mut map, &img);
        assert_eq!(&map.labels[44..46], &[0, 1]);
        assert_eq!(map.labels[54], 4);
    }

    #[test]
    fn unrelated_palette_color_cannot_fill_an_antialiased_gap() {
        let mut map = LabelMap {
            width: 9,
            height: 9,
            labels: (0..81).map(|i| if i % 9 < 4 { 0 } else { 1 }).collect(),
            colors: vec![
                Color::new(157, 111, 173, 255),
                Color::new(253, 253, 251, 255),
                Color::new(250, 193, 215, 255),
            ],
        };
        map.labels[40] = 2;
        map.labels[21] = 2;
        let pixels = map
            .labels
            .iter()
            .enumerate()
            .flat_map(|(i, &l)| {
                let color = if i == 40 {
                    Color::new(204, 177, 207, 255)
                } else {
                    map.colors[l as usize]
                };
                [color.r, color.g, color.b, 255]
            })
            .collect();
        let img = crate::ColorImage::from_rgba(9, 9, pixels).unwrap();
        snap_transitions(&mut map, &img);
        assert_eq!(map.labels[40], 0);
        assert_eq!(map.labels[21], 2);
    }
}
