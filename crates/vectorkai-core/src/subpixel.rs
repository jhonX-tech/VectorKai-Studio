//! Ubicación subpíxel a partir de la cobertura de las dos tintas que comparten el borde.
//! Cada arista se mide entre centros de píxeles. Un tercer color nunca mueve la frontera.
use crate::colorfit::blend;
use crate::ir::{ColorImage, LabelMap, PointF64, PointI32, OUTSIDE};

#[derive(Clone, Copy, Default)]
struct Offset {
    x: f64,
    y: f64,
    mixed: bool,
}

/// Los nodos donde se encuentran tres o más regiones se mantienen idénticos
/// para todos sus segmentos. Un anillo devuelve el punto inicial repetido.
pub fn refine_segment_subpixel(
    points: &[PointI32],
    left: u32,
    right: u32,
    pin_endpoints: bool,
    img: &ColorImage,
    map: &LabelMap,
) -> Vec<PointF64> {
    let mut out: Vec<_> = points
        .iter()
        .map(|p| PointF64::new(p.x as f64, p.y as f64))
        .collect();
    let n = points.len();
    if n < 3
        || left == OUTSIDE
        || right == OUTSIDE
        || img.width != map.width
        || img.height != map.height
    {
        return out;
    }
    let (Some(&a), Some(&b)) = (
        map.colors.get(left as usize),
        map.colors.get(right as usize),
    ) else {
        return out;
    };

    // La normal derecha de (dx,dy) es (-dy,dx) con el eje vertical hacia abajo.
    let edge = |u: PointI32, v: PointI32| -> Offset {
        let dx = v.x - u.x;
        let dy = v.y - u.y;
        let (lx, ly, rx, ry) = match (dx, dy) {
            (1, 0) => (u.x, u.y - 1, u.x, u.y),
            (-1, 0) => (v.x, v.y, v.x, v.y - 1),
            (0, 1) => (u.x, u.y, u.x - 1, u.y),
            (0, -1) => (v.x - 1, v.y, v.x, v.y),
            _ => return Offset::default(),
        };
        if map.label_at(lx, ly) != left || map.label_at(rx, ry) != right {
            return Offset::default();
        }
        let l = img.get_pixel(lx as u32, ly as u32);
        let r = img.get_pixel(rx as u32, ry as u32);
        let (Some(tl), Some(tr)) = (blend(a, b, l, 20.0), blend(a, b, r, 20.0)) else {
            return Offset::default();
        };
        if tr - tl < 0.15 {
            return Offset::default();
        }
        // Color derecho en el píxel izquierdo resta cobertura al izquierdo.
        // El límite mantiene el punto dentro de las dos celdas participantes.
        let shift = (1.0 - tr - tl).clamp(-0.48, 0.48);
        Offset {
            x: -(dy as f64) * shift,
            y: dx as f64 * shift,
            mixed: tl > 0.055 || tr < 0.945,
        }
    };

    let closed = !pin_endpoints && points[0] == points[n - 1];
    let mut incoming = if closed {
        edge(points[n - 2], points[0])
    } else {
        Offset::default()
    };
    for i in 0..n - 1 {
        let outgoing = edge(points[i], points[i + 1]);
        if i > 0 || closed {
            let prev = if i == 0 { points[n - 2] } else { points[i - 1] };
            let cur = points[i];
            let next = points[i + 1];
            let turn = prev.x != next.x && prev.y != next.y;
            // En una escalera suavizada usar la media de los centros de las
            // aristas corregidas. En un vértice nítido conservar la esquina.
            if !turn || incoming.mixed || outgoing.mixed {
                let bend = if turn { 0.25 } else { 0.0 };
                out[i].x += 0.5 * (incoming.x + outgoing.x)
                    + bend * ((prev.x - cur.x) + (next.x - cur.x)) as f64;
                out[i].y += 0.5 * (incoming.y + outgoing.y)
                    + bend * ((prev.y - cur.y) + (next.y - cur.y)) as f64;
            }
        }
        incoming = outgoing;
    }
    if closed {
        out[n - 1] = out[0];
    }
    out
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::Color;
    #[test]
    fn coverage_moves_boundary_toward_mixed_cell_and_is_reversible() {
        let path = [
            PointI32::new(2, 0),
            PointI32::new(2, 1),
            PointI32::new(2, 2),
        ];
        // Al bajar, el color a la izquierda del recorrido ocupa la derecha de la pantalla.
        let map = LabelMap {
            width: 4,
            height: 2,
            labels: [0, 0, 1, 1].repeat(2),
            colors: vec![Color::new(0, 0, 0, 255), Color::new(255, 255, 255, 255)],
        };
        for (left, right, expected) in [(64, 255, 1.75), (0, 191, 2.25), (0, 255, 2.)] {
            let pixels = [0, left, right, 255]
                .repeat(2)
                .into_iter()
                .flat_map(|v| [v, v, v, 255])
                .collect();
            let img = ColorImage::from_rgba(4, 2, pixels).unwrap();
            let f = refine_segment_subpixel(&path, 1, 0, true, &img, &map);
            let mut reverse = path;
            reverse.reverse();
            let b = refine_segment_subpixel(&reverse, 0, 1, true, &img, &map);
            assert!((f[1].x - expected).abs() < 0.002);
            assert!(f[1].dist_sq(b[1]) < 1e-20);
            assert_eq!(f[0], PointF64::new(2., 0.));
            assert_eq!(f[2], PointF64::new(2., 2.));
        }
    }

    #[test]
    fn closed_ring_and_three_color_junction_stay_connected() {
        let a = Color::new(30, 50, 90, 255);
        let b = Color::new(250, 250, 250, 255);
        let c = Color::new(250, 30, 70, 255);
        let map = LabelMap {
            width: 4,
            height: 4,
            labels: vec![0, 0, 0, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 0, 0, 0],
            colors: vec![a, b, c],
        };
        let pixels = map
            .labels
            .iter()
            .enumerate()
            .flat_map(|(i, &l)| {
                let color = if i == 5 {
                    Color::new(210, 210, 220, 255)
                } else {
                    map.colors[l as usize]
                };
                [color.r, color.g, color.b, 255]
            })
            .collect();
        let img = ColorImage::from_rgba(4, 4, pixels).unwrap();
        let points = [
            (1, 1),
            (2, 1),
            (3, 1),
            (3, 2),
            (3, 3),
            (2, 3),
            (1, 3),
            (1, 2),
            (1, 1),
        ]
        .map(|(x, y)| PointI32::new(x, y));
        let ring = refine_segment_subpixel(&points, 0, 1, false, &img, &map);
        assert_eq!(ring.first(), ring.last());
        assert_ne!(ring[0], PointF64::new(1., 1.));
        let mut junction = map;
        junction.labels[1] = 2;
        let graph = crate::mosaic::extract_boundary_graph(&junction);
        let node = graph
            .nodes
            .iter()
            .position(|n| n.corner == points[0])
            .unwrap() as u32;
        let mut attached = 0;
        for seg in &graph.segments {
            let pts =
                refine_segment_subpixel(&seg.points, seg.left, seg.right, true, &img, &junction);
            if seg.start_node == Some(node) {
                assert_eq!(pts[0], PointF64::new(1., 1.));
                attached += 1;
            }
            if seg.end_node == Some(node) {
                assert_eq!(*pts.last().unwrap(), PointF64::new(1., 1.));
                attached += 1;
            }
        }
        assert_eq!(attached, 3);
    }
}
