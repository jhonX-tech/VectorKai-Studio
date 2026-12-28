//! Eje de trazos oscuros. Adelgazamiento de Zhang-Suen y recorrido de aristas.
use std::fmt::Write;
use vectorkai_core::{
    fitter::fit_segment_f64,
    ir::{FittedGeom, PointF64},
    ColorImage, FitMode, FitOptions,
};

fn neighbors(i: usize, w: usize) -> [usize; 8] {
    [
        i - w,
        i - w + 1,
        i + 1,
        i + w + 1,
        i + w,
        i + w - 1,
        i - 1,
        i - w - 1,
    ]
}
fn mask(a: &[u8], i: usize, w: usize) -> u8 {
    let mut m = 0;
    for (d, j) in neighbors(i, w).into_iter().enumerate() {
        m |= a[j] << d;
    }
    m
}
fn removable(m: u8, step: usize) -> bool {
    if !(2..=6).contains(&m.count_ones()) || (m & !m.rotate_left(1)).count_ones() != 1 {
        return false;
    }
    let blocks = if step == 0 {
        [0x15, 0x54]
    } else {
        [0x45, 0x51]
    };
    blocks.iter().all(|b| m & b != *b)
}
fn thin(a: &mut [u8], w: usize) -> Result<(), String> {
    let mut todo = Vec::new();
    for (i, &v) in a.iter().enumerate() {
        if v == 1 && mask(a, i, w) != 255 {
            todo.push(i);
        }
    }
    let mut marked = vec![false; a.len()];
    let mut rounds = 0;
    let mut work = 0usize;
    while !todo.is_empty() {
        work += todo.len();
        if work > 140_000_000 {
            return Err("Demasiado detalle para línea central. Reduce la resolución.".into());
        }
        let mut deleted = Vec::new();
        for step in 0..2 {
            let first = deleted.len();
            for &i in &todo {
                if a[i] == 1 && removable(mask(a, i, w), step) {
                    deleted.push(i);
                }
            }
            for &i in &deleted[first..] {
                a[i] = 0;
            }
            if step == 0 {
                // La segunda subiteración también examina el borde recién expuesto.
                for &i in &deleted {
                    for j in neighbors(i, w) {
                        if a[j] == 1 && !marked[j] {
                            marked[j] = true;
                            todo.push(j);
                        }
                    }
                }
                for &i in &todo {
                    marked[i] = false;
                }
            }
        }
        if deleted.is_empty() {
            break;
        }
        todo.clear();
        for &i in &deleted {
            for j in neighbors(i, w) {
                if a[j] == 1 && !marked[j] {
                    marked[j] = true;
                    todo.push(j);
                }
            }
        }
        for &i in &todo {
            marked[i] = false;
        }
        rounds += 1;
        if rounds > 4096 {
            return Err("Trazo demasiado ancho.".into());
        }
    }
    Ok(())
}
fn edges(m: u8) -> u8 {
    // No añadir una diagonal que cruza un vecino ortogonal ya conectado.
    m & !(0xaa & (m.rotate_left(1) | m.rotate_right(1)))
}
// En rectas aisladas, el adelgazamiento puede retraer las puntas.
// Recuperar solo extremos respaldados por tinta, descontando medio grosor.
fn straight_axis(line: &[PointF64], ink: &[u8], w: usize) -> Option<Vec<PointF64>> {
    let n = line.len() as f64;
    if n < 32. {
        return None;
    }
    let cx = line.iter().map(|p| p.x).sum::<f64>() / n;
    let cy = line.iter().map(|p| p.y).sum::<f64>() / n;
    let (mut xy, mut diff) = (0., 0.);
    for p in line {
        let x = p.x - cx;
        let y = p.y - cy;
        xy += x * y;
        diff += x * x - y * y;
    }
    let (uy, ux) = (0.5 * (2. * xy).atan2(diff)).sin_cos();
    let mut lo = f64::INFINITY;
    let mut hi = f64::NEG_INFINITY;
    let mut residual = 0.;
    for p in line {
        let x = p.x - cx;
        let y = p.y - cy;
        let d = x * uy - y * ux;
        if d.abs() > 1.1 {
            return None;
        }
        residual += d * d;
        let t = x * ux + y * uy;
        lo = lo.min(t);
        hi = hi.max(t);
    }
    if hi - lo < 32. || residual / n > 0.22 {
        return None;
    }
    let at = |t: f64| PointF64::new(cx + t * ux, cy + t * uy);
    let inside = |t: f64, d: f64| {
        let p = at(t);
        let x = (p.x - uy * d).floor() as isize + 1;
        let y = (p.y + ux * d).floor() as isize + 1;
        x > 0
            && x < w as isize - 1
            && y > 0
            && y < (ink.len() / w) as isize - 1
            && ink[y as usize * w + x as usize] != 0
    };
    let end = |t: f64, sign: f64| {
        let mut widths = [0.; 3];
        for (j, width) in widths.iter_mut().enumerate() {
            let pos = t - sign * (4. + j as f64 * 3.);
            for side in [-1., 1.] {
                let mut r = 0.;
                while r < 48. && inside(pos, side * r) {
                    r += 0.25;
                }
                *width += r;
            }
        }
        widths.sort_by(f64::total_cmp);
        let mut extra = 0.;
        while extra < 64. && inside(t + sign * extra, 0.) {
            extra += 0.25;
        }
        t + sign * (extra - widths[1] * 0.5).clamp(0., 24.)
    };
    Some(vec![at(end(lo, -1.)), at(end(hi, 1.))])
}
pub fn svg(image: &ColorImage, threshold: u8, invert: bool) -> Result<String, String> {
    let (width, height) = (image.width as usize, image.height as usize);
    if width.saturating_mul(height) > 12_000_000 || width.max(height) > 16000 {
        return Err("Línea central admite hasta 12 MP y 16000 px por lado.".into());
    }
    let w = width + 2;
    let mut a = vec![0u8; w * (height + 2)];
    for (i, rgba) in image.pixels.as_chunks::<4>().0.iter().enumerate() {
        let c = vectorkai_core::ir::Color::new(rgba[0], rgba[1], rgba[2], rgba[3]);
        let l = c.luma() as u32;
        let tone = if invert { 255 - l } else { l };
        let gray = 255 - (255 - tone) * u32::from(c.a) / 255;
        if gray < u32::from(threshold) {
            a[(i / width + 1) * w + i % width + 1] = 1;
        }
    }
    let ink = a.clone();
    thin(&mut a, w)?;
    let mut graph = vec![0u8; a.len()];
    let mut points = 0usize;
    for (i, &v) in a.iter().enumerate() {
        if v == 1 {
            graph[i] = edges(mask(&a, i, w));
            points += 1;
        }
    }
    if points > 1_000_000 {
        return Err("Más de un millón de puntos. Reduce la imagen.".into());
    }
    let mut remaining = graph.clone();
    let mut paths = String::new();
    let mut count = 0;
    let coord = |i: usize| PointF64::new((i % w) as f64 - 0.5, (i / w) as f64 - 0.5);
    // Primero extremos y bifurcaciones. Después, ciclos sin extremos.
    for loops in [false, true] {
        for (start, &degree) in graph.iter().enumerate() {
            if (degree.count_ones() == 2) != loops {
                continue;
            }
            while remaining[start] != 0 {
                let mut i = start;
                let mut line = vec![coord(start)];
                loop {
                    let d = remaining[i].trailing_zeros() as usize;
                    remaining[i] &= !(1 << d);
                    i = neighbors(i, w)[d];
                    remaining[i] &= !(1 << ((d + 4) % 8));
                    line.push(coord(i));
                    if i == start || graph[i].count_ones() != 2 || remaining[i] == 0 {
                        break;
                    }
                }
                let ring = i == start;
                let options = FitOptions {
                    mode: FitMode::Polygon,
                    epsilon: 0.72,
                    ..FitOptions::default()
                };
                let FittedGeom::Polyline(mut p) = fit_segment_f64(&line, ring, options) else {
                    unreachable!()
                };
                if !ring && graph[start].count_ones() == 1 && graph[i].count_ones() == 1 {
                    if let Some(axis) = straight_axis(&line, &ink, w) {
                        p = axis;
                    }
                }
                if ring && p.len() < 4 {
                    p = line;
                }
                if ring {
                    p.pop();
                }
                if p.len() < 2 {
                    continue;
                }
                count += 1;
                if count > 20000 {
                    return Err("Más de 20000 rutas. Revisa el umbral.".into());
                }
                paths.push_str("    <path fill=\"none\" stroke=\"#191919\" stroke-width=\"1\" stroke-linejoin=\"round\" d=\"");
                for (k, v) in p.iter().enumerate() {
                    write!(
                        paths,
                        "{}{:.3} {:.3}",
                        if k == 0 { 'M' } else { 'L' },
                        v.x,
                        v.y
                    )
                    .unwrap();
                }
                if ring {
                    paths.push('Z');
                }
                paths.push_str("\"/>\n");
            }
        }
    }
    if count == 0 {
        return Err("No se encontraron líneas. Ajusta el umbral o invierte la imagen.".into());
    }
    Ok(format!(
        r##"<svg xmlns="http://www.w3.org/2000/svg" xmlns:inkscape="http://www.inkscape.org/namespaces/inkscape" width="{width}" height="{height}" viewBox="0 0 {width} {height}">
  <g id="centerline" inkscape:groupmode="layer" inkscape:label="Centerline" data-color="#191919" data-shapes="{count}">
{paths}  </g>
</svg>"##
    ))
}
#[cfg(test)]
mod tests {
    use super::*;

    fn draw(f: impl Fn(i32, i32) -> bool) -> ColorImage {
        ColorImage {
            width: 81,
            height: 81,
            pixels: (0..6561)
                .flat_map(|i| {
                    let v = if f(i % 81 - 40, i / 81 - 40) { 0 } else { 255 };
                    [v, v, v, 255]
                })
                .collect(),
        }
    }
    #[test]
    fn straight_and_cross() {
        for k in [0, 1, 3, 5, 8] {
            let im = draw(|x, y| x.abs() <= 30 && y.abs() <= k);
            let s = svg(&im, 128, false).unwrap();
            assert_eq!(s.matches("<path ").count(), 1);
            assert_eq!(s.matches('L').count(), 1);
        }
        let cross = draw(|x, y| x.abs().max(y.abs()) <= 30 && x.abs().min(y.abs()) <= 3);
        assert_eq!(
            svg(&cross, 128, false).unwrap().matches("<path ").count(),
            4
        );
    }
    #[test]
    fn diagonal_ring_and_alpha() {
        let diagonal = draw(|x, y| (x - y).abs() <= 3 && x.abs() <= 30);
        assert_eq!(
            svg(&diagonal, 128, false)
                .unwrap()
                .matches("<path ")
                .count(),
            1
        );
        let ring = draw(|x, y| (400..=784).contains(&(x * x + y * y)));
        let s = svg(&ring, 128, false).unwrap();
        assert_eq!(s.matches("<path ").count(), 1);
        assert!(s.contains("Z\""));
        let mut blank = draw(|_, _| true);
        for p in blank.pixels.as_chunks_mut::<4>().0.iter_mut() {
            p[3] = 0;
        }
        assert!(svg(&blank, 128, false).is_err());
        assert!(svg(&blank, 128, true).is_err());
    }
}
