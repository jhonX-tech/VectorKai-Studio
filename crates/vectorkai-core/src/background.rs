//! Quita únicamente el fondo conectado al borde. Conserva islas interiores del mismo color.
use crate::{ir::OUTSIDE, oklab::Oklab, Color, ColorImage, LabelMap};

pub fn remove_background(img: &mut ColorImage, alpha_threshold: u8, tolerance: f64) -> bool {
    let w = img.width as usize;
    let h = img.height as usize;
    let get = |i: usize| img.get_pixel((i % w) as u32, (i / w) as u32);
    let Some(mask) = border_mask(w, h, get, alpha_threshold, tolerance) else {
        return false;
    };
    for (px, state) in img.pixels.as_chunks_mut::<4>().0.iter_mut().zip(mask) {
        if state == 2 {
            px[3] = 0;
        }
    }
    true
}

/// En un mosaico, quitar el fondo después de ajustar la paleta conserva la
/// información del antialias y no borra islas interiores del mismo color.
pub fn remove_map_background(map: &mut LabelMap, tolerance: f64) -> bool {
    let get = |i: usize| {
        map.colors
            .get(map.labels[i] as usize)
            .copied()
            .unwrap_or_default()
    };
    let Some(mask) = border_mask(map.width as usize, map.height as usize, get, 1, tolerance) else {
        return false;
    };
    for (lbl, state) in map.labels.iter_mut().zip(mask) {
        if state == 2 {
            *lbl = OUTSIDE;
        }
    }
    true
}

fn border_mask(
    w: usize,
    h: usize,
    get: impl Fn(usize) -> Color,
    alpha_threshold: u8,
    tolerance: f64,
) -> Option<Vec<u8>> {
    let n = w * h;
    if n == 0 {
        return None;
    }
    let corners = [get(0), get(w - 1), get(n - w), get(n - 1)];
    let tol_sq = tolerance * tolerance;
    let similar = |c: Color, target: Oklab| {
        c.a >= alpha_threshold && Oklab::from_color(c).dist_sq(target) <= tol_sq
    };
    let bg = corners
        .iter()
        .copied()
        .filter(|c| c.a >= alpha_threshold)
        .map(Oklab::from_color)
        .find(|&ref_lab| corners.iter().filter(|&&c| similar(c, ref_lab)).count() >= 3)?;
    let mut seen = vec![0u8; n];
    let mut stack = Vec::new();
    for x in 0..w {
        stack.extend([x, n - w + x]);
    }
    for y in 1..h.saturating_sub(1) {
        stack.extend([y * w, y * w + w - 1]);
    }
    let mut count = 0;
    while let Some(i) = stack.pop() {
        if seen[i] != 0 {
            continue;
        }
        seen[i] = 1;
        if !similar(get(i), bg) {
            continue;
        }
        seen[i] = 2;
        count += 1;
        let x = i % w;
        if x > 0 && seen[i - 1] == 0 {
            stack.push(i - 1);
        }
        if x + 1 < w && seen[i + 1] == 0 {
            stack.push(i + 1);
        }
        if i >= w && seen[i - w] == 0 {
            stack.push(i - w);
        }
        if i + w < n && seen[i + w] == 0 {
            stack.push(i + w);
        }
    }
    // Nunca producir un documento vacío al borrar un fondo de color sólido.
    if count == 0 || count == n || !(0..n).any(|i| seen[i] != 2 && get(i).a >= alpha_threshold) {
        return None;
    }
    Some(seen)
}
