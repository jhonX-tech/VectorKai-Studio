use crate::ir::{Color, ColorImage, LabelMap, OUTSIDE};
use crate::oklab::Oklab;

struct UnionFind {
    parent: Vec<u32>,
    size: Vec<u32>,
    sum_l: Vec<f64>,
    sum_a: Vec<f64>,
    sum_b: Vec<f64>,
}

impl UnionFind {
    fn new(labs: &[Oklab]) -> Self {
        let n = labs.len();
        let mut sum_l = Vec::with_capacity(n);
        let mut sum_a = Vec::with_capacity(n);
        let mut sum_b = Vec::with_capacity(n);
        for l in labs {
            sum_l.push(l.l);
            sum_a.push(l.a);
            sum_b.push(l.b);
        }
        Self {
            parent: (0..n as u32).collect(),
            size: vec![1; n],
            sum_l,
            sum_a,
            sum_b,
        }
    }

    #[inline]
    fn find(&mut self, mut x: u32) -> u32 {
        while self.parent[x as usize] != x {
            let p = self.parent[x as usize];
            self.parent[x as usize] = self.parent[p as usize];
            x = p;
        }
        x
    }

    #[inline]
    fn mean_lab(&self, root: u32) -> Oklab {
        let r = root as usize;
        let inv = 1.0 / (self.size[r] as f64);
        Oklab {
            l: self.sum_l[r] * inv,
            a: self.sum_a[r] * inv,
            b: self.sum_b[r] * inv,
        }
    }

    /// Une dos regiones solo si sus colores PROMEDIO (centroides OKLab) siguen cerca.
    /// Evita el "derrame de color" (single-linkage drift) en degradados y piel/madera.
    #[inline]
    fn try_union_anchored(&mut self, a: u32, b: u32, centroid_thresh_sq: f64) {
        let ra = self.find(a);
        let rb = self.find(b);
        if ra == rb {
            return;
        }
        let ma = self.mean_lab(ra);
        let mb = self.mean_lab(rb);
        if ma.dist_sq(mb) > centroid_thresh_sq {
            return;
        }
        let (big, small) = if self.size[ra as usize] < self.size[rb as usize] {
            (rb, ra)
        } else {
            (ra, rb)
        };
        self.parent[small as usize] = big;
        self.size[big as usize] += self.size[small as usize];
        self.sum_l[big as usize] += self.sum_l[small as usize];
        self.sum_a[big as usize] += self.sum_a[small as usize];
        self.sum_b[big as usize] += self.sum_b[small as usize];
    }
}

/// Una sola conversión por imagen, aun cuando se procesan varios niveles.
pub(crate) struct Prepared<'a> {
    img: &'a ColorImage,
    labs: Vec<Oklab>,
    active: Vec<bool>,
}

impl<'a> Prepared<'a> {
    pub(crate) fn new(img: &'a ColorImage, alpha_threshold: u8) -> Self {
        let n = img.pixels.len() / 4;
        let mut labs = Vec::with_capacity(n);
        let mut active = Vec::with_capacity(n);
        let mut last = None;
        let mut lab = Oklab::default();
        for px in img.pixels.as_chunks::<4>().0 {
            let visible = px[3] >= alpha_threshold;
            active.push(visible);
            if visible {
                let rgb = Color::new(px[0], px[1], px[2], 255);
                if last != Some(rgb) {
                    lab = Oklab::from_color(rgb);
                    last = Some(rgb);
                }
            }
            labs.push(if visible { lab } else { Oklab::default() });
        }
        Self { img, labs, active }
    }
}

/// Segmentación por color anclada a centroide OKLab + protección de alto contraste para texto/ojos/líneas.
pub fn segment_color(
    img: &ColorImage,
    color_threshold: f64,
    filter_speckle: usize,
    alpha_threshold: u8,
) -> LabelMap {
    segment_color_constrained(img, color_threshold, filter_speckle, alpha_threshold, None)
}

/// Segmentación restringida por un `LabelMap` padre (`constraint`):
/// solo une dos píxeles si además comparten la misma etiqueta en el nivel grueso anterior.
/// Garantiza un árbol de anidamiento exacto para el modo `Stacked`.
pub fn segment_color_constrained(
    img: &ColorImage,
    color_threshold: f64,
    filter_speckle: usize,
    alpha_threshold: u8,
    constraint: Option<&LabelMap>,
) -> LabelMap {
    segment_prepared(
        &Prepared::new(img, alpha_threshold),
        color_threshold,
        filter_speckle,
        constraint,
        true,
    )
}

pub(crate) fn segment_prepared(
    source: &Prepared<'_>,
    color_threshold: f64,
    filter_speckle: usize,
    constraint: Option<&LabelMap>,
    clean_edges: bool,
) -> LabelMap {
    let Prepared { img, labs, active } = source;
    let w = img.width as usize;
    let h = img.height as usize;
    let n = w * h;
    let edge_thresh_sq = color_threshold * color_threshold;
    // El centroide puede alejarse hasta 1.45x del umbral de borde — suficiente para un plano con leve ruido,
    // pero detiene el sangrado entre degradados (ej. cara de Santa vs barba vs fondo).
    let centroid_thresh = (color_threshold * 1.45).max(0.015);
    let centroid_thresh_sq = centroid_thresh * centroid_thresh;

    let mut uf = UnionFind::new(labs);

    // Primera pasada: bordes suaves 4-conectados anclados a centroide OKLab.
    for y in 0..h {
        for x in 0..w {
            let idx = y * w + x;
            if !active[idx] {
                continue;
            }
            let lab = labs[idx];
            let my_parent = constraint.map(|m| m.labels[idx]).unwrap_or(0);
            if x + 1 < w {
                let r = idx + 1;
                let same_parent = constraint.map(|m| m.labels[r] == my_parent).unwrap_or(true);
                if same_parent && active[r] && lab.dist_sq(labs[r]) <= edge_thresh_sq {
                    uf.try_union_anchored(idx as u32, r as u32, centroid_thresh_sq);
                }
            }
            if y + 1 < h {
                let d = idx + w;
                let same_parent = constraint.map(|m| m.labels[d] == my_parent).unwrap_or(true);
                if same_parent && active[d] && lab.dist_sq(labs[d]) <= edge_thresh_sq {
                    uf.try_union_anchored(idx as u32, d as u32, centroid_thresh_sq);
                }
            }
        }
    }

    // Compactar etiquetas a 0..K y calcular color promedio por región.
    let mut root_to_lbl = vec![OUTSIDE; n];
    let mut labels = vec![OUTSIDE; n];
    let mut sum_rgb: Vec<[u64; 3]> = Vec::new();
    let mut counts: Vec<u64> = Vec::new();

    for y in 0..h {
        for x in 0..w {
            let idx = y * w + x;
            if !active[idx] {
                continue;
            }
            let r = uf.find(idx as u32) as usize;
            let lbl = if root_to_lbl[r] == OUTSIDE {
                let new_id = sum_rgb.len() as u32;
                root_to_lbl[r] = new_id;
                sum_rgb.push([0, 0, 0]);
                counts.push(0);
                new_id
            } else {
                root_to_lbl[r]
            };
            labels[idx] = lbl;
            let c = img.get_pixel(x as u32, y as u32);
            sum_rgb[lbl as usize][0] += c.r as u64;
            sum_rgb[lbl as usize][1] += c.g as u64;
            sum_rgb[lbl as usize][2] += c.b as u64;
            counts[lbl as usize] += 1;
        }
    }

    drop(uf);
    drop(root_to_lbl);
    let mut colors: Vec<Color> = sum_rgb
        .iter()
        .zip(counts.iter())
        .map(|(s, &cnt)| {
            let r = s[0].checked_div(cnt).unwrap_or(0) as u8;
            let g = s[1].checked_div(cnt).unwrap_or(0) as u8;
            let b = s[2].checked_div(cnt).unwrap_or(0) as u8;
            Color::new(r, g, b, 255)
        })
        .collect();

    drop(sum_rgb);
    // Filtrado inteligente de motas:
    // NO borra detalles finos de alto contraste (ojos negros, brillos blancos, letras pequeñas).
    // Solo absorbe una mota pequeña si su vecino es perceptualmente parecido.
    if filter_speckle > 0 && !colors.is_empty() {
        let region_labs: Vec<Oklab> = colors.iter().map(|&c| Oklab::from_color(c)).collect();
        let mut remap: Vec<u32> = (0..colors.len() as u32).collect();
        let max_absorb_dist_sq = 0.20 * 0.20;

        for y in 0..h {
            for x in 0..w {
                let idx = y * w + x;
                let lbl = labels[idx];
                if lbl == OUTSIDE || counts[lbl as usize] as usize >= filter_speckle {
                    continue;
                }
                if remap[lbl as usize] != lbl {
                    continue;
                }
                let mut best_neighbor = OUTSIDE;
                let mut best_d = f64::INFINITY;
                let my_lab = region_labs[lbl as usize];
                let neighs = [
                    (x.wrapping_sub(1), y, x > 0),
                    (x + 1, y, x + 1 < w),
                    (x, y.wrapping_sub(1), y > 0),
                    (x, y + 1, y + 1 < h),
                ];
                for (nx, ny, ok) in neighs {
                    if !ok {
                        continue;
                    }
                    let nl = labels[ny * w + nx];
                    if nl == OUTSIDE || nl == lbl {
                        continue;
                    }
                    // Respetar frontera del nivel padre cuando hay restricción jerárquica.
                    if let Some(cm) = constraint {
                        if cm.labels[ny * w + nx] != cm.labels[idx] {
                            continue;
                        }
                    }
                    let nl_mapped = remap[nl as usize];
                    let d = my_lab.dist_sq(region_labs[nl_mapped as usize]);
                    if d < best_d {
                        best_d = d;
                        best_neighbor = nl_mapped;
                    }
                }
                // Si el tamaño es diminuto (<=2 px) absorbe siempre; si es 3..filter_speckle solo si no hay alto contraste.
                let is_tiny = counts[lbl as usize] <= 2;
                if best_neighbor != OUTSIDE && (is_tiny || best_d <= max_absorb_dist_sq) {
                    remap[lbl as usize] = best_neighbor;
                }
            }
        }

        for lbl in &mut labels {
            if *lbl != OUTSIDE {
                let mut cur = *lbl;
                for _ in 0..8 {
                    let next = remap[cur as usize];
                    if next == cur {
                        break;
                    }
                    cur = next;
                }
                *lbl = cur;
            }
        }

        // Compactar etiquetas sobrantes.
        let mut used = vec![OUTSIDE; colors.len()];
        let mut new_colors = Vec::new();
        for lbl in &mut labels {
            if *lbl == OUTSIDE {
                continue;
            }
            let old = *lbl as usize;
            if used[old] == OUTSIDE {
                used[old] = new_colors.len() as u32;
                new_colors.push(colors[old]);
            }
            *lbl = used[old];
        }
        colors = new_colors;
    }

    // Pasada de limpieza de halos anti-aliasing (píxeles de borde intermedios entre dos regiones sólidas).
    // Si un píxel está estrictamente ENTRE el color OKLab de dos vecinos opuestos (izq/der o arr/aba),
    // se asigna al extremo más cercano (sin crear una "banda fantasma" de sombra).
    // Nota: `subpixel.rs` sigue leyendo la imagen original para ubicar la curva con precisión sub-píxel.
    if clean_edges && colors.len() >= 3 {
        let orig_labels = labels.clone();
        for y in 1..h.saturating_sub(1) {
            for x in 1..w.saturating_sub(1) {
                let idx = y * w + x;
                let cur = orig_labels[idx];
                if cur == OUTSIDE {
                    continue;
                }
                if orig_labels[idx - 1] == cur
                    && orig_labels[idx + 1] == cur
                    && orig_labels[idx - w] == cur
                    && orig_labels[idx + w] == cur
                {
                    continue;
                }
                let p = labs[idx];
                let pairs = [
                    (idx - 1, idx + 1), // horizontal
                    (idx - w, idx + w), // vertical
                ];
                for &(i1, i2) in &pairs {
                    let l1 = orig_labels[i1];
                    let l2 = orig_labels[i2];
                    if l1 == OUTSIDE || l2 == OUTSIDE || l1 == l2 {
                        continue;
                    }
                    // Solo actuar si ambos lados son regiones distintas al píxel actual (banda fina de transición).
                    if l1 == cur || l2 == cur {
                        continue;
                    }
                    if let Some(parent) = constraint {
                        if parent.labels[i1] != parent.labels[idx]
                            || parent.labels[i2] != parent.labels[idx]
                        {
                            continue;
                        }
                    }
                    let a = labs[i1];
                    let b = labs[i2];
                    let dl = b.l - a.l;
                    let da = b.a - a.a;
                    let db = b.b - a.b;
                    let len_sq = dl * dl + da * da + db * db;
                    if len_sq < 0.004 {
                        continue;
                    }
                    let t = ((p.l - a.l) * dl + (p.a - a.a) * da + (p.b - a.b) * db) / len_sq;
                    if t > -0.05 && t < 1.05 {
                        let proj_l = a.l + t * dl;
                        let proj_a = a.a + t * da;
                        let proj_b = a.b + t * db;
                        let perp_sq = (p.l - proj_l).powi(2)
                            + (p.a - proj_a).powi(2)
                            + (p.b - proj_b).powi(2);
                        // Distancia perpendicular pequeña respecto al salto A <-> B => es halo/anti-aliasing puro.
                        if perp_sq <= len_sq * 0.06 {
                            labels[idx] = if t < 0.5 { l1 } else { l2 };
                            break;
                        }
                    }
                }
            }
        }
    }

    LabelMap {
        width: img.width,
        height: img.height,
        labels,
        colors,
    }
}

/// Segmentación binaria (blanco y negro) por umbral de luminancia.
pub fn segment_binary(img: &ColorImage, threshold: u8, alpha_threshold: u8) -> LabelMap {
    let w = img.width as usize;
    let h = img.height as usize;
    let mut labels = vec![OUTSIDE; w * h];
    let t = threshold as f64;

    for y in 0..img.height {
        for x in 0..img.width {
            let c = img.get_pixel(x, y);
            if c.a < alpha_threshold {
                continue;
            }
            let idx = (y as usize) * w + (x as usize);
            labels[idx] = if c.luma() < t { 0 } else { 1 };
        }
    }

    LabelMap {
        width: img.width,
        height: img.height,
        labels,
        colors: vec![Color::new(0, 0, 0, 255), Color::new(255, 255, 255, 255)],
    }
}
