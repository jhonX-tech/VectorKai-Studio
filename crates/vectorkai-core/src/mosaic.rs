//! Extracción de grafo de bordes (BoundaryGraph) para composición Mosaic sin grietas.
//!
//! Principio tomado de la arquitectura v1.0 de VTracer:
//! - Cada esquina de píxel `(x,y)` en la grilla `(W+1) x (H+1)` tiene 4 posibles aristas N/E/S/W.
//! - Esquina con grado >= 3 se convierte en NODO (incluye tableros A B / B A y bordes con OUTSIDE).
//! - Cada segmento compartido entre dos regiones se ajusta UNA sola vez.
//! - La cara vecina reutiliza exactamente el mismo segmento invertido: cero grietas por construcción.

use std::collections::BTreeMap;

use crate::fitter::FitOptions;
use crate::ir::{FittedGeom, LabelMap, PathCmd, PointI32, VectorDoc, VectorShape, OUTSIDE};

// Direcciones: 0=N (0,-1), 1=E (+1,0), 2=S (0,+1), 3=W (-1,0)
const DX: [i32; 4] = [0, 1, 0, -1];
const DY: [i32; 4] = [-1, 0, 1, 0];

#[inline]
fn opp(dir: usize) -> usize {
    (dir + 2) & 3
}

/// Etiqueta del píxel a la izquierda y derecha al salir de la esquina `c=(x,y)` en dirección `dir` (espacio y-down).
#[inline]
fn side_labels(map: &LabelMap, x: i32, y: i32, dir: usize) -> (u32, u32) {
    match dir {
        0 => (map.label_at(x - 1, y - 1), map.label_at(x, y - 1)), // N: left=NW, right=NE
        1 => (map.label_at(x, y - 1), map.label_at(x, y)),         // E: left=NE, right=SE
        2 => (map.label_at(x, y), map.label_at(x - 1, y)),         // S: left=SE, right=SW
        _ => (map.label_at(x - 1, y), map.label_at(x - 1, y - 1)), // W: left=SW, right=NW
    }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct SegRef {
    pub seg: u32,
    pub forward: bool,
}

#[derive(Clone, Debug)]
pub struct Node {
    pub corner: PointI32,
    pub out: [Option<SegRef>; 4],
}

#[derive(Clone, Debug)]
pub struct Segment {
    pub points: Vec<PointI32>,
    pub left: u32,
    pub right: u32,
    pub start_node: Option<u32>,
    pub end_node: Option<u32>,
}

#[derive(Clone, Debug)]
pub struct Face {
    pub region: u32,
    pub contours: Vec<Vec<SegRef>>,
}

#[derive(Clone, Debug)]
pub struct BoundaryGraph {
    pub nodes: Vec<Node>,
    pub segments: Vec<Segment>,
    pub faces: Vec<Face>,
}

/// Calcula el id único de una arista unitaria no dirigida (horizontal o vertical).
#[inline]
fn edge_key(w: usize, h: usize, x: i32, y: i32, dir: usize) -> usize {
    let h_total = w * (h + 1);
    match dir {
        1 => (y as usize) * w + (x as usize), // Horizontal (x,y)->(x+1,y)
        3 => (y as usize) * w + ((x - 1) as usize), // Horizontal (x-1,y)->(x,y)
        2 => h_total + (x as usize) * h + (y as usize), // Vertical (x,y)->(x,y+1)
        _ => h_total + (x as usize) * h + ((y - 1) as usize), // Vertical (x,y-1)->(x,y)
    }
}

pub fn extract_boundary_graph(map: &LabelMap) -> BoundaryGraph {
    let w = map.width as usize;
    let h = map.height as usize;
    let cw = w.checked_add(1).expect("Ancho demasiado grande");
    let ch = h.checked_add(1).expect("Alto demasiado grande");
    let total_corners = cw.checked_mul(ch).expect("Dimensiones demasiado grandes");

    // Paso A: clasificar esquinas y crear nodos donde grado >= 3.
    let mut corner_mask = vec![0u8; total_corners];
    let mut corner_to_node = vec![u32::MAX; total_corners];
    let mut nodes: Vec<Node> = Vec::new();

    for y in 0..=h as i32 {
        for x in 0..=w as i32 {
            let nw = map.label_at(x - 1, y - 1);
            let ne = map.label_at(x, y - 1);
            let se = map.label_at(x, y);
            let sw = map.label_at(x - 1, y);

            let mut mask = 0u8;
            if nw != ne {
                mask |= 1 << 0;
            } // N
            if ne != se {
                mask |= 1 << 1;
            } // E
            if sw != se {
                mask |= 1 << 2;
            } // S
            if nw != sw {
                mask |= 1 << 3;
            } // W

            let idx = (y as usize) * cw + (x as usize);
            corner_mask[idx] = mask;
            if mask.count_ones() >= 3 {
                let nid = nodes.len() as u32;
                corner_to_node[idx] = nid;
                nodes.push(Node {
                    corner: PointI32::new(x, y),
                    out: [None; 4],
                });
            }
        }
    }

    let h_edges = w.checked_mul(ch).expect("Overflow en aristas horizontales");
    let v_edges = cw.checked_mul(h).expect("Overflow en aristas verticales");
    let total_edges = h_edges
        .checked_add(v_edges)
        .expect("Overflow en total de aristas");
    let mut visited_edge = vec![false; total_edges];
    let mut segments: Vec<Segment> = Vec::new();

    // Paso B: trazar segmentos de nodo a nodo.
    for nid in 0..nodes.len() {
        let start = nodes[nid].corner;
        let smask = corner_mask[(start.y as usize) * cw + (start.x as usize)];
        for d0 in 0..4 {
            if (smask & (1 << d0)) == 0 {
                continue;
            }
            let ek0 = edge_key(w, h, start.x, start.y, d0);
            if visited_edge[ek0] {
                continue;
            }

            let (left, right) = side_labels(map, start.x, start.y, d0);
            let mut pts = vec![start];
            let mut cx = start.x;
            let mut cy = start.y;
            let mut dir = d0;

            let end_nid = loop {
                visited_edge[edge_key(w, h, cx, cy, dir)] = true;
                cx += DX[dir];
                cy += DY[dir];
                pts.push(PointI32::new(cx, cy));

                let cidx = (cy as usize) * cw + (cx as usize);
                let maybe_node = corner_to_node[cidx];
                if maybe_node != u32::MAX {
                    break maybe_node;
                }

                // Esquina grado 2: única arista saliente distinta de la dirección de entrada.
                let mask = corner_mask[cidx];
                let back = opp(dir);
                let mut next_dir = dir;
                for nd in 0..4 {
                    if nd != back && (mask & (1 << nd)) != 0 {
                        next_dir = nd;
                        break;
                    }
                }
                dir = next_dir;
            };

            let end_in_dir = opp(dir);
            let seg_id = segments.len() as u32;
            segments.push(Segment {
                points: pts,
                left,
                right,
                start_node: Some(nid as u32),
                end_node: Some(end_nid),
            });
            nodes[nid].out[d0] = Some(SegRef {
                seg: seg_id,
                forward: true,
            });
            nodes[end_nid as usize].out[end_in_dir] = Some(SegRef {
                seg: seg_id,
                forward: false,
            });
        }
    }

    // Paso C: trazar anillos cerrados (componentes solo con esquinas de grado 2).
    for y in 0..=h as i32 {
        for x in 0..=w as i32 {
            let mask = corner_mask[(y as usize) * cw + (x as usize)];
            if mask == 0 || mask.count_ones() >= 3 {
                continue;
            }
            for d0 in 0..4 {
                if (mask & (1 << d0)) == 0 {
                    continue;
                }
                let ek0 = edge_key(w, h, x, y, d0);
                if visited_edge[ek0] {
                    continue;
                }
                let (left, right) = side_labels(map, x, y, d0);
                let mut pts = vec![PointI32::new(x, y)];
                let mut cx = x;
                let mut cy = y;
                let mut dir = d0;
                loop {
                    let ek = edge_key(w, h, cx, cy, dir);
                    if visited_edge[ek] {
                        break;
                    }
                    visited_edge[ek] = true;
                    cx += DX[dir];
                    cy += DY[dir];
                    pts.push(PointI32::new(cx, cy));
                    if cx == x && cy == y {
                        break;
                    }
                    let cmask = corner_mask[(cy as usize) * cw + (cx as usize)];
                    let back = opp(dir);
                    for nd in 0..4 {
                        if nd != back && (cmask & (1 << nd)) != 0 {
                            dir = nd;
                            break;
                        }
                    }
                }
                if pts.len() >= 4 {
                    segments.push(Segment {
                        points: pts,
                        left,
                        right,
                        start_node: None,
                        end_node: None,
                    });
                }
            }
        }
    }

    // Paso D: ensamblar ciclos cerrados (contornos) por cada región con el giro más cerrado a la derecha.
    let mut visited_half = vec![[false; 2]; segments.len()]; // [0]=forward (left), [1]=reverse (right)
    let mut faces_map: BTreeMap<u32, Vec<Vec<SegRef>>> = BTreeMap::new();

    for sid in 0..segments.len() {
        let seg = &segments[sid];
        // Anillos sin nodos.
        if seg.start_node.is_none() {
            if seg.left != OUTSIDE {
                faces_map.entry(seg.left).or_default().push(vec![SegRef {
                    seg: sid as u32,
                    forward: true,
                }]);
            }
            if seg.right != OUTSIDE {
                faces_map.entry(seg.right).or_default().push(vec![SegRef {
                    seg: sid as u32,
                    forward: false,
                }]);
            }
            continue;
        }

        for dir_flag in [true, false] {
            let hidx = if dir_flag { 0 } else { 1 };
            let region = if dir_flag { seg.left } else { seg.right };
            if region == OUTSIDE || visited_half[sid][hidx] {
                continue;
            }

            let mut contour = Vec::new();
            let mut cur = SegRef {
                seg: sid as u32,
                forward: dir_flag,
            };

            loop {
                let chidx = if cur.forward { 0 } else { 1 };
                if visited_half[cur.seg as usize][chidx] {
                    break;
                }
                visited_half[cur.seg as usize][chidx] = true;
                contour.push(cur);

                let cseg = &segments[cur.seg as usize];
                let end_nid = if cur.forward {
                    cseg.end_node.unwrap()
                } else {
                    cseg.start_node.unwrap()
                };
                // Dirección saliente final del segmento actual.
                let npts = cseg.points.len();
                let (p_prev, p_last) = if cur.forward {
                    (cseg.points[npts - 2], cseg.points[npts - 1])
                } else {
                    (cseg.points[1], cseg.points[0])
                };
                let incoming_dir = match (p_prev.x - p_last.x, p_prev.y - p_last.y) {
                    (0, -1) => 0,
                    (1, 0) => 1,
                    (0, 1) => 2,
                    _ => 3,
                };

                // Girar lo más a la derecha (en espacio y-down: sentido horario desde incoming_dir -> +1, +2, +3, 0).
                let node = &nodes[end_nid as usize];
                let mut next_opt = None;
                for offset in [1usize, 2, 3, 0] {
                    let cand_dir = (incoming_dir + offset) & 3;
                    if let Some(sref) = node.out[cand_dir] {
                        let sref_reg = if sref.forward {
                            segments[sref.seg as usize].left
                        } else {
                            segments[sref.seg as usize].right
                        };
                        if sref_reg == region {
                            next_opt = Some(sref);
                            break;
                        }
                    }
                }
                match next_opt {
                    Some(nref) => cur = nref,
                    None => break,
                }
            }

            if !contour.is_empty() {
                faces_map.entry(region).or_default().push(contour);
            }
        }
    }

    let faces = faces_map
        .into_iter()
        .map(|(region, contours)| Face { region, contours })
        .collect();

    BoundaryGraph {
        nodes,
        segments,
        faces,
    }
}

/// Compone el documento vectorial final ajustando CADA segmento compartido una sola vez.
pub fn compose_mosaic(map: &LabelMap, fit: FitOptions) -> VectorDoc {
    compose_mosaic_with_image(map, fit, None)
}

/// Compone el mosaico aplicando refinamiento sub-píxel cuando se pasa la imagen original (`img`).
/// Solo se activa en modo `Polygon` / `Spline` (en modo `Pixel` se preservan coordenadas enteras exactas).
pub fn compose_mosaic_with_image(
    map: &LabelMap,
    fit: FitOptions,
    img: Option<&crate::ir::ColorImage>,
) -> VectorDoc {
    let mut pixel_counts = vec![0usize; map.colors.len()];
    for &lbl in &map.labels {
        if lbl != OUTSIDE && (lbl as usize) < pixel_counts.len() {
            pixel_counts[lbl as usize] += 1;
        }
    }

    let graph = extract_boundary_graph(map);
    let use_subpixel = fit.mode != crate::fitter::FitMode::Pixel && img.is_some();

    // Ajustar cada segmento una única vez.
    let fitted: Vec<FittedGeom> = graph
        .segments
        .iter()
        .map(|seg| {
            let is_ring = seg.start_node.is_none();
            if use_subpixel {
                let refined = crate::subpixel::refine_segment_subpixel(
                    &seg.points,
                    seg.left,
                    seg.right,
                    !is_ring,
                    img.unwrap(),
                    map,
                );
                crate::fitter::fit_segment_f64(&refined, is_ring, fit)
            } else {
                crate::fitter::fit_segment(&seg.points, is_ring, fit)
            }
        })
        .collect();

    let mut shapes = Vec::with_capacity(graph.faces.len());
    for face in graph.faces {
        let color = map
            .colors
            .get(face.region as usize)
            .copied()
            .unwrap_or_default();
        let pixel_count = pixel_counts.get(face.region as usize).copied().unwrap_or(0);
        let mut subpaths = Vec::with_capacity(face.contours.len());
        for contour in face.contours {
            let mut cmds = Vec::new();
            for (idx, sref) in contour.iter().enumerate() {
                match &fitted[sref.seg as usize] {
                    FittedGeom::Polyline(pts) if !pts.is_empty() => {
                        if sref.forward {
                            if idx == 0 {
                                cmds.push(PathCmd::MoveTo(pts[0]));
                            }
                            cmds.extend(pts.iter().skip(1).copied().map(PathCmd::LineTo));
                        } else {
                            if idx == 0 {
                                cmds.push(PathCmd::MoveTo(pts[pts.len() - 1]));
                            }
                            cmds.extend(pts.iter().rev().skip(1).copied().map(PathCmd::LineTo));
                        }
                    }
                    FittedGeom::Beziers(curves) if !curves.is_empty() => {
                        if sref.forward {
                            if idx == 0 {
                                cmds.push(PathCmd::MoveTo(curves[0][0]));
                            }
                            cmds.extend(curves.iter().map(|c| PathCmd::CubicTo(c[1], c[2], c[3])));
                        } else {
                            if idx == 0 {
                                cmds.push(PathCmd::MoveTo(curves[curves.len() - 1][3]));
                            }
                            cmds.extend(
                                curves
                                    .iter()
                                    .rev()
                                    .map(|c| PathCmd::CubicTo(c[2], c[1], c[0])),
                            );
                        }
                    }
                    _ => {}
                }
            }
            if !cmds.is_empty() {
                cmds.push(PathCmd::Close);
                subpaths.push(cmds);
            }
        }
        if !subpaths.is_empty() {
            shapes.push(VectorShape {
                color,
                region_id: face.region,
                pixel_count,
                level: 0,
                subpaths,
            });
        }
    }

    shapes.sort_by(|a, b| {
        b.pixel_count
            .cmp(&a.pixel_count)
            .then_with(|| a.region_id.cmp(&b.region_id))
    });

    VectorDoc {
        width: map.width,
        height: map.height,
        shapes,
    }
}
