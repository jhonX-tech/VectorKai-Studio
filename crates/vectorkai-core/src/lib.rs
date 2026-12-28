//! # VectorKai Core
//!
//! Motor puro de vectorización raster → SVG sin I/O (compatible con WASM):
//!
//! ```text
//! ColorImage -> Segment (OKLab Union-Find) -> ColorFit (OKLab k-means++) -> Mosaic (BoundaryGraph sin grietas) -> Layers -> SvgWriter
//! ```

pub mod auto;
mod auto_model;
pub mod background;
pub mod colorfit;
pub mod editable;
pub mod error;
pub mod fitter;
pub mod ir;
pub mod layers;
mod line_features;
mod line_model;
pub mod mosaic;
pub mod oklab;
pub mod primitives;
pub mod segment;
pub mod subpixel;
pub mod svg;

pub use error::Error;
pub use fitter::{FitMode, FitOptions};
pub use ir::{Color, ColorImage, LabelMap, VectorDoc};
pub use layers::{build_layers, color_name_es, LayerGroup, LayerMode};
pub use svg::SvgOptions;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Layout {
    /// Mosaico plano de 1 nivel sin grietas (usa micro-stroke opcional).
    Mosaic,
    /// Apilado jerárquico grueso -> fino con árbol de fusión OKLab y poda de redundancia (sin stroke).
    Stacked,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum ColorMode {
    Color,
    Binary,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Preset {
    Logo,
    Poster,
    Photo,
    PixelArt,
    Binary,
}

#[derive(Debug, Clone)]
pub struct Config {
    pub layout: Layout,
    /// Cantidad de niveles jerárquicos en modo `Stacked` (por defecto: 3).
    pub levels: usize,
    /// Factor multiplicador entre niveles en modo `Stacked` (t·r², t·r, t).
    pub level_ratio: f64,
    /// Umbral OKLab de redundancia respecto al ancestro emitido más cercano en `Stacked`.
    /// Si es `None`, usa `color_threshold / 2.0`.
    pub redundancy_eps: Option<f64>,
    pub color_mode: ColorMode,
    /// Umbral de agrupación perceptual OKLab en distancia euclidiana LINEAL (0.01..0.30).
    /// Internamente se eleva al cuadrado (`dist_sq`) para evitar `sqrt` en el bucle caliente.
    pub color_threshold: f64,
    /// Umbral de luminancia para modo binario (0..255).
    pub binary_threshold: u8,
    /// Umbral de opacidad alfa para considerar un píxel visible.
    pub alpha_threshold: u8,
    /// Tamaño mínimo de región en píxeles (motas más pequeñas se absorben).
    pub filter_speckle: usize,
    /// Número máximo de colores de paleta (0 = sin cuantización adicional).
    pub max_colors: usize,
    /// En modo automático, detener la selección cuando los tonos restantes son similares.
    pub auto_palette: bool,
    pub fit: FitOptions,
    pub svg: SvgOptions,
}

impl Default for Config {
    fn default() -> Self {
        Self::from_preset(Preset::Logo)
    }
}

impl Config {
    pub fn from_preset(preset: Preset) -> Self {
        match preset {
            Preset::Logo => Self {
                layout: Layout::Mosaic,
                levels: 3,
                level_ratio: 2.0,
                redundancy_eps: None,
                color_mode: ColorMode::Color,
                color_threshold: 0.045,
                binary_threshold: 128,
                alpha_threshold: 128,
                filter_speckle: 6,
                max_colors: 16,
                auto_palette: true,
                fit: FitOptions {
                    mode: FitMode::Spline,
                    epsilon: 1.05,
                    smooth_iterations: 1,
                    corner_threshold_deg: 60.0,
                },
                svg: SvgOptions {
                    precision: 2,
                    layer_mode: LayerMode::Color,
                    layer_color_threshold: 0.055,
                    anti_seam_stroke: true,
                    detect_primitives: true,
                },
            },
            Preset::Poster => Self {
                layout: Layout::Stacked,
                levels: 3,
                level_ratio: 2.0,
                redundancy_eps: None,
                color_mode: ColorMode::Color,
                color_threshold: 0.08,
                binary_threshold: 128,
                alpha_threshold: 128,
                filter_speckle: 10,
                max_colors: 24,
                auto_palette: false,
                fit: FitOptions {
                    mode: FitMode::Spline,
                    epsilon: 1.25,
                    smooth_iterations: 1,
                    corner_threshold_deg: 65.0,
                },
                svg: SvgOptions {
                    precision: 2,
                    layer_mode: LayerMode::Color,
                    layer_color_threshold: 0.075,
                    anti_seam_stroke: false,
                    detect_primitives: true,
                },
            },
            Preset::Photo => Self {
                layout: Layout::Stacked,
                levels: 3,
                level_ratio: 2.0,
                redundancy_eps: None,
                color_mode: ColorMode::Color,
                color_threshold: 0.055,
                binary_threshold: 128,
                alpha_threshold: 128,
                filter_speckle: 4,
                max_colors: 0,
                auto_palette: false,
                fit: FitOptions {
                    mode: FitMode::Spline,
                    epsilon: 0.55,
                    smooth_iterations: 1,
                    corner_threshold_deg: 55.0,
                },
                svg: SvgOptions {
                    precision: 2,
                    layer_mode: LayerMode::Color,
                    layer_color_threshold: 0.065,
                    anti_seam_stroke: false,
                    detect_primitives: true,
                },
            },
            Preset::PixelArt => Self {
                layout: Layout::Mosaic,
                levels: 1,
                level_ratio: 2.0,
                redundancy_eps: None,
                color_mode: ColorMode::Color,
                color_threshold: 0.015,
                binary_threshold: 128,
                alpha_threshold: 128,
                filter_speckle: 0,
                max_colors: 0,
                auto_palette: false,
                fit: FitOptions {
                    mode: FitMode::Pixel,
                    epsilon: 0.0,
                    smooth_iterations: 0,
                    corner_threshold_deg: 0.0,
                },
                svg: SvgOptions {
                    precision: 0,
                    layer_mode: LayerMode::Color,
                    layer_color_threshold: 0.02,
                    anti_seam_stroke: true,
                    detect_primitives: false,
                },
            },
            Preset::Binary => Self {
                layout: Layout::Mosaic,
                levels: 1,
                level_ratio: 2.0,
                redundancy_eps: None,
                color_mode: ColorMode::Binary,
                color_threshold: 0.0,
                binary_threshold: 128,
                alpha_threshold: 128,
                filter_speckle: 4,
                max_colors: 0,
                auto_palette: false,
                fit: FitOptions {
                    mode: FitMode::Spline,
                    epsilon: 0.9,
                    smooth_iterations: 1,
                    corner_threshold_deg: 60.0,
                },
                svg: SvgOptions {
                    precision: 2,
                    layer_mode: LayerMode::Color,
                    layer_color_threshold: 0.05,
                    anti_seam_stroke: true,
                    detect_primitives: true,
                },
            },
        }
    }

    pub fn effective_svg_options(&self) -> SvgOptions {
        let mut opts = self.svg;
        if self.layout == Layout::Stacked {
            opts.anti_seam_stroke = false;
        }
        opts
    }

    pub fn run(&self, img: &ColorImage) -> Result<VectorDoc, Error> {
        self.run_with_background(img, false).map(|(doc, _)| doc)
    }

    /// Devuelve el documento y si se pudo retirar el fondo exterior.
    pub fn run_with_background(
        &self,
        img: &ColorImage,
        remove: bool,
    ) -> Result<(VectorDoc, bool), Error> {
        if self.color_mode == ColorMode::Binary {
            let mut map = segment::segment_binary(img, self.binary_threshold, self.alpha_threshold);
            let removed = remove && background::remove_map_background(&mut map, 0.06);
            return Ok((mosaic::compose_mosaic(&map, self.fit), removed));
        }

        if self.layout == Layout::Stacked && self.levels > 1 {
            // Una máscara compartida mantiene el mismo recorte en toda la jerarquía.
            if remove {
                let mut copy = img.clone();
                let removed = background::remove_background(&mut copy, self.alpha_threshold, 0.06);
                return Ok((self.run_stacked(&copy), removed));
            }
            return Ok((self.run_stacked(img), false));
        }

        let mut map = segment::segment_prepared(
            &segment::Prepared::new(img, self.alpha_threshold),
            self.color_threshold,
            self.filter_speckle,
            None,
            self.fit.mode != FitMode::Pixel,
        );
        self.apply_palette(&mut map, false);
        if self.auto_palette && self.fit.mode != FitMode::Pixel {
            colorfit::snap_transitions(&mut map, img);
        }
        let removed = remove && background::remove_map_background(&mut map, 0.06);
        Ok((
            mosaic::compose_mosaic_with_image(&map, self.fit, Some(img)),
            removed,
        ))
    }

    fn apply_palette(&self, map: &mut LabelMap, preserve_regions: bool) {
        if self.max_colors > 0 {
            colorfit::fit_palette(map, self.max_colors, self.auto_palette, preserve_regions);
        }
    }

    fn run_stacked(&self, img: &ColorImage) -> VectorDoc {
        let levels = self.levels.max(1);
        let ratio = self.level_ratio.max(1.05);
        let red_eps = self
            .redundancy_eps
            .unwrap_or(self.color_threshold * 0.5)
            .max(0.0);
        let red_eps_sq = red_eps * red_eps;

        let source = segment::Prepared::new(img, self.alpha_threshold);
        let mut parent: Option<LabelMap> = None;
        let mut visible: Vec<oklab::Oklab> = Vec::new();
        let mut all_shapes = Vec::new();
        for k in 0..levels {
            let exp = (levels - 1 - k) as i32;
            let mut map = segment::segment_prepared(
                &source,
                self.color_threshold * ratio.powi(exp),
                self.filter_speckle,
                parent.as_ref(),
                self.fit.mode != FitMode::Pixel,
            );
            if k + 1 == levels {
                // Dos hijos de color idéntico pueden tener distintos ancestros.
                self.apply_palette(&mut map, true);
            }
            // Como los hijos están contenidos en una única región padre, basta
            // guardar el color visible por región en lugar de por píxel.
            let mut colors: Vec<_> = map
                .colors
                .iter()
                .copied()
                .map(oklab::Oklab::from_color)
                .collect();
            let mut emit = vec![true; colors.len()];
            if let Some(prev) = parent.take() {
                let mut ancestors = vec![ir::OUTSIDE; colors.len()];
                for (&child, &ancestor) in map.labels.iter().zip(&prev.labels) {
                    if child != ir::OUTSIDE {
                        ancestors[child as usize] = ancestor;
                    }
                }
                for (i, ancestor) in ancestors.into_iter().enumerate() {
                    if ancestor == ir::OUTSIDE {
                        emit[i] = false;
                    } else {
                        let old = visible[ancestor as usize];
                        if colors[i].dist_sq(old) <= red_eps_sq {
                            emit[i] = false;
                            colors[i] = old;
                        }
                    }
                }
            }
            if emit.iter().any(|&v| v) {
                let doc = mosaic::compose_mosaic_with_image(&map, self.fit, Some(img));
                for mut shape in doc.shapes {
                    if emit[shape.region_id as usize] {
                        shape.level = k;
                        all_shapes.push(shape);
                    }
                }
            }
            visible = colors;
            parent = Some(map);
        }

        VectorDoc {
            width: img.width,
            height: img.height,
            shapes: all_shapes,
        }
    }

    pub fn to_svg(&self, img: &ColorImage) -> Result<String, Error> {
        let doc = self.run(img)?;
        Ok(svg::write_svg(&doc, self.effective_svg_options()))
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::mosaic::extract_boundary_graph;
    use crate::oklab::Oklab;

    #[test]
    fn oklab_distance_is_perceptually_ordered() {
        let red = Oklab::from_color(Color::new(220, 40, 40, 255));
        let dark_red = Oklab::from_color(Color::new(200, 35, 35, 255));
        let blue = Oklab::from_color(Color::new(40, 60, 220, 255));
        assert!(red.dist_sq(dark_red) < red.dist_sq(blue));
    }

    #[test]
    fn checkerboard_creates_degree4_junction_node() {
        let map = LabelMap {
            width: 2,
            height: 2,
            labels: vec![0, 1, 1, 0],
            colors: vec![Color::new(255, 0, 0, 255), Color::new(0, 0, 255, 255)],
        };
        let g = extract_boundary_graph(&map);
        assert!(g.nodes.iter().any(|n| n.corner.x == 1 && n.corner.y == 1));
        assert_eq!(g.faces.len(), 2);
    }

    #[test]
    fn reversed_bezier_matches_exact_endpoints() {
        let geom = ir::FittedGeom::Beziers(vec![[
            ir::PointF64::new(0.0, 0.0),
            ir::PointF64::new(1.0, 2.0),
            ir::PointF64::new(3.0, 2.0),
            ir::PointF64::new(4.0, 0.0),
        ]]);
        let rev = geom.reversed();
        if let ir::FittedGeom::Beziers(cs) = rev {
            assert_eq!(cs[0][0], ir::PointF64::new(4.0, 0.0));
            assert_eq!(cs[0][3], ir::PointF64::new(0.0, 0.0));
        } else {
            panic!("esperado Beziers");
        }
    }

    #[test]
    fn color_names_spanish_are_accurate() {
        assert_eq!(color_name_es(Color::new(220, 30, 30, 255)), "Rojo");
        assert_eq!(color_name_es(Color::new(30, 100, 240, 255)), "Azul");
        assert_eq!(color_name_es(Color::new(250, 220, 20, 255)), "Amarillo");
        assert_eq!(color_name_es(Color::new(25, 180, 70, 255)), "Verde");
        assert_eq!(color_name_es(Color::new(10, 10, 10, 255)), "Negro");
        assert_eq!(color_name_es(Color::new(250, 250, 250, 255)), "Blanco");
    }

    #[test]
    fn pipeline_produces_named_svg_layers_background_first() {
        let w = 24u32;
        let h = 24u32;
        let mut pixels = Vec::with_capacity((w * h * 4) as usize);
        for y in 0..h {
            for x in 0..w {
                if (8..16).contains(&x) && (8..16).contains(&y) {
                    pixels.extend_from_slice(&[230, 40, 40, 255]); // rojo pequeño (frente)
                } else {
                    pixels.extend_from_slice(&[25, 110, 230, 255]); // azul grande (fondo)
                }
            }
        }
        let img = ColorImage::from_rgba(w, h, pixels).unwrap();
        let cfg = Config::from_preset(Preset::Logo);
        let doc = cfg.run(&img).unwrap();
        let layers = build_layers(&doc, LayerMode::Color, cfg.svg.layer_color_threshold);
        assert_eq!(layers.len(), 2);
        assert!(layers[0].is_background);
        assert_eq!(color_name_es(layers[0].color), "Azul");
        assert!(!layers[1].is_background);
        assert_eq!(color_name_es(layers[1].color), "Rojo");

        let svg = svg::write_svg(&doc, cfg.svg);
        assert!(svg.contains("inkscape:groupmode=\"layer\""));
        assert!(svg.contains("Fondo - Azul"));
        assert!(svg.contains("Rojo"));
        assert!(svg.trim_end().ends_with("</svg>"));
    }

    #[test]
    fn deterministic_svg_output_across_runs() {
        let w = 20u32;
        let h = 20u32;
        let mut pixels = Vec::with_capacity((w * h * 4) as usize);
        for y in 0..h {
            for x in 0..w {
                if x < 10 && y < 10 {
                    pixels.extend_from_slice(&[240, 60, 60, 255]);
                } else if x >= 10 && y < 10 {
                    pixels.extend_from_slice(&[60, 200, 90, 255]);
                } else {
                    pixels.extend_from_slice(&[50, 90, 230, 255]);
                }
            }
        }
        let img = ColorImage::from_rgba(w, h, pixels).unwrap();
        let cfg = Config::from_preset(Preset::Logo);
        let svg1 = cfg.to_svg(&img).unwrap();
        let svg2 = cfg.to_svg(&img).unwrap();
        assert_eq!(svg1, svg2);
    }

    #[test]
    fn mosaic_segments_separate_distinct_regions() {
        let map = LabelMap {
            width: 6,
            height: 6,
            labels: vec![
                0, 0, 0, 1, 1, 1, 0, 0, 0, 1, 1, 1, 0, 0, 2, 2, 1, 1, 0, 0, 2, 2, 1, 1, 3, 3, 3, 3,
                3, 3, 3, 3, 3, 3, 3, 3,
            ],
            colors: vec![
                Color::new(255, 0, 0, 255),
                Color::new(0, 255, 0, 255),
                Color::new(0, 0, 255, 255),
                Color::new(255, 255, 0, 255),
            ],
        };
        let g = extract_boundary_graph(&map);
        assert!(!g.segments.is_empty());
        for seg in &g.segments {
            assert_ne!(seg.left, seg.right);
        }
        assert_eq!(g.faces.len(), 4);
    }

    #[test]
    fn nested_donut_island_produces_multiple_subpaths() {
        // Azul exterior -> hueco amarillo -> isla azul interior
        let w = 12u32;
        let h = 12u32;
        let mut pixels = Vec::with_capacity((w * h * 4) as usize);
        for y in 0..h {
            for x in 0..w {
                let in_ring = (2..10).contains(&x) && (2..10).contains(&y);
                let in_island = (4..8).contains(&x) && (4..8).contains(&y);
                if in_ring && !in_island {
                    pixels.extend_from_slice(&[250, 210, 20, 255]); // anillo amarillo
                } else {
                    pixels.extend_from_slice(&[20, 90, 230, 255]); // fondo + isla azul
                }
            }
        }
        let img = ColorImage::from_rgba(w, h, pixels).unwrap();
        let cfg = Config::from_preset(Preset::PixelArt);
        let doc = cfg.run(&img).unwrap();
        // Al menos 3 regiones separadas (fondo exterior, anillo amarillo, isla azul interior)
        assert!(doc.shapes.len() >= 3);
        let svg = svg::write_svg(&doc, cfg.svg);
        assert!(svg.contains("fill-rule=\"evenodd\""));
    }

    #[test]
    fn alpha_transparency_omits_transparent_pixels() {
        let w = 10u32;
        let h = 10u32;
        let mut pixels = Vec::with_capacity((w * h * 4) as usize);
        for y in 0..h {
            for x in 0..w {
                if (3..7).contains(&x) && (3..7).contains(&y) {
                    pixels.extend_from_slice(&[220, 40, 40, 255]);
                } else {
                    pixels.extend_from_slice(&[0, 0, 0, 0]);
                }
            }
        }
        let img = ColorImage::from_rgba(w, h, pixels).unwrap();
        let cfg = Config::from_preset(Preset::Logo);
        let doc = cfg.run(&img).unwrap();
        assert_eq!(doc.shapes.len(), 1);
    }

    #[test]
    fn region_pixel_counts_sum_to_canvas_area() {
        let w = 16u32;
        let h = 12u32;
        let mut pixels = Vec::with_capacity((w * h * 4) as usize);
        for y in 0..h {
            for x in 0..w {
                if x < 6 {
                    pixels.extend_from_slice(&[220, 40, 40, 255]);
                } else if y < 6 {
                    pixels.extend_from_slice(&[40, 180, 90, 255]);
                } else {
                    pixels.extend_from_slice(&[35, 95, 225, 255]);
                }
            }
        }
        let img = ColorImage::from_rgba(w, h, pixels).unwrap();
        let map = segment::segment_color(&img, 0.045, 4, 128);
        assert_eq!(map.labels.len(), (w * h) as usize);
        let mut counts = vec![0usize; map.colors.len()];
        for &lbl in &map.labels {
            assert_ne!(lbl, ir::OUTSIDE);
            counts[lbl as usize] += 1;
        }
        let sum: usize = counts.iter().sum();
        assert_eq!(sum, (w * h) as usize);
    }

    #[test]
    fn mosaic_topology_invariants_hold() {
        let w = 8u32;
        let h = 8u32;
        let mut pixels = Vec::with_capacity((w * h * 4) as usize);
        for y in 0..h {
            for x in 0..w {
                if x < 4 && y < 4 {
                    pixels.extend_from_slice(&[255, 0, 0, 255]);
                } else if x >= 4 && y < 4 {
                    pixels.extend_from_slice(&[0, 255, 0, 255]);
                } else if x < 4 {
                    pixels.extend_from_slice(&[0, 0, 255, 255]);
                } else {
                    pixels.extend_from_slice(&[255, 255, 0, 255]);
                }
            }
        }
        let img = ColorImage::from_rgba(w, h, pixels).unwrap();
        let map = segment::segment_color(&img, 0.04, 0, 128);
        let g = extract_boundary_graph(&map);
        for n in &g.nodes {
            assert!(n.corner.x >= 0 && n.corner.x <= w as i32);
            assert!(n.corner.y >= 0 && n.corner.y <= h as i32);
        }
        for seg in &g.segments {
            assert_ne!(seg.left, seg.right);
            assert!(seg.left != ir::OUTSIDE || seg.right != ir::OUTSIDE);
        }
    }

    #[test]
    fn stacked_nesting_invariant() {
        let w = 16u32;
        let h = 16u32;
        let mut pixels = Vec::with_capacity((w * h * 4) as usize);
        for y in 0..h {
            for x in 0..w {
                let r = (20 + x * 14) as u8;
                let g = (40 + y * 10) as u8;
                let b = if x < 8 { 200 } else { 80 };
                pixels.extend_from_slice(&[r, g, b, 255]);
            }
        }
        let img = ColorImage::from_rgba(w, h, pixels).unwrap();
        let coarse = segment::segment_color_constrained(&img, 0.20, 0, 128, None);
        let fine = segment::segment_color_constrained(&img, 0.08, 0, 128, Some(&coarse));

        // Cada región fina pertenece a una ÚNICA región gruesa (anidamiento exacto).
        let mut fine_to_parent = vec![None; fine.colors.len()];
        for (px, &fl) in fine.labels.iter().enumerate() {
            if fl == ir::OUTSIDE {
                continue;
            }
            let pl = coarse.labels[px];
            match fine_to_parent[fl as usize] {
                None => fine_to_parent[fl as usize] = Some(pl),
                Some(prev) => {
                    assert_eq!(prev, pl, "región fina partida entre dos padres distintos")
                }
            }
        }
    }

    #[test]
    fn stacked_redundancy_huge_eps_keeps_only_level0() {
        let w = 12u32;
        let h = 12u32;
        let mut pixels = Vec::with_capacity((w * h * 4) as usize);
        for y in 0..h {
            for x in 0..w {
                let b = (180 + x * 4 + y * 2).min(255) as u8;
                pixels.extend_from_slice(&[40, 110, b, 255]);
            }
        }
        let img = ColorImage::from_rgba(w, h, pixels).unwrap();
        let mut cfg = Config::from_preset(Preset::Photo);
        cfg.layout = Layout::Stacked;
        cfg.levels = 3;
        cfg.redundancy_eps = Some(10.0); // enorme => solo se emite nivel 0
        let doc = cfg.run(&img).unwrap();
        assert!(!doc.shapes.is_empty());
        assert!(doc.shapes.iter().all(|s| s.level == 0));
    }

    #[test]
    fn stacked_levels_one_matches_mosaic_shape_count() {
        let w = 12u32;
        let h = 12u32;
        let mut pixels = Vec::with_capacity((w * h * 4) as usize);
        for y in 0..h {
            for x in 0..w {
                if x < 6 && y < 6 {
                    pixels.extend_from_slice(&[220, 40, 40, 255]);
                } else {
                    pixels.extend_from_slice(&[30, 120, 230, 255]);
                }
            }
        }
        let img = ColorImage::from_rgba(w, h, pixels).unwrap();
        let mut c_mosaic = Config::from_preset(Preset::Logo);
        c_mosaic.layout = Layout::Mosaic;
        let mut c_stacked = c_mosaic.clone();
        c_stacked.layout = Layout::Stacked;
        c_stacked.levels = 1;
        assert_eq!(
            c_mosaic.run(&img).unwrap().shapes.len(),
            c_stacked.run(&img).unwrap().shapes.len()
        );
    }

    #[test]
    fn stacked_produces_no_stroke_attribute() {
        let w = 12u32;
        let h = 12u32;
        let mut pixels = Vec::with_capacity((w * h * 4) as usize);
        for y in 0..h {
            for x in 0..w {
                if x < 6 && y < 6 {
                    pixels.extend_from_slice(&[220, 40, 40, 255]);
                } else {
                    pixels.extend_from_slice(&[30, 120, 230, 255]);
                }
            }
        }
        let img = ColorImage::from_rgba(w, h, pixels).unwrap();
        let cfg = Config::from_preset(Preset::Photo);
        assert_eq!(cfg.layout, Layout::Stacked);
        let svg = cfg.to_svg(&img).unwrap();
        assert!(!svg.contains("stroke="));
    }

    #[test]
    fn subpixel_refinement_preserves_pinned_endpoints() {
        let w = 8u32;
        let h = 8u32;
        let mut pixels = Vec::with_capacity((w * h * 4) as usize);
        for _y in 0..h {
            for x in 0..w {
                if x < 4 {
                    pixels.extend_from_slice(&[20, 40, 200, 255]);
                } else if x == 4 {
                    // Píxel de transición anti-aliasing
                    pixels.extend_from_slice(&[120, 120, 180, 255]);
                } else {
                    pixels.extend_from_slice(&[245, 245, 245, 255]);
                }
            }
        }
        let img = ColorImage::from_rgba(w, h, pixels).unwrap();
        let map = segment::segment_color(&img, 0.05, 0, 128);
        let pts = vec![
            ir::PointI32::new(4, 0),
            ir::PointI32::new(4, 3),
            ir::PointI32::new(4, 7),
        ];
        let refined = subpixel::refine_segment_subpixel(
            &pts,
            map.label_at(3, 3),
            map.label_at(5, 3),
            true,
            &img,
            &map,
        );
        assert_eq!(refined.len(), pts.len());
        // Extremos deben quedar exactamente fijos
        assert_eq!(refined[0], ir::PointF64::new(4.0, 0.0));
        assert_eq!(refined[2], ir::PointF64::new(4.0, 7.0));
    }

    #[test]
    fn detects_circle_primitive() {
        let mut cmds = Vec::new();
        let n = 32;
        for i in 0..=n {
            let theta = (i as f64 / n as f64) * std::f64::consts::TAU;
            let p = ir::PointF64::new(50.0 + 20.0 * theta.cos(), 50.0 + 20.0 * theta.sin());
            if i == 0 {
                cmds.push(ir::PathCmd::MoveTo(p));
            } else {
                cmds.push(ir::PathCmd::LineTo(p));
            }
        }
        cmds.push(ir::PathCmd::Close);
        let shape = ir::VectorShape {
            color: Color::new(200, 100, 220, 255),
            region_id: 0,
            pixel_count: 100,
            level: 0,
            subpaths: vec![cmds],
        };
        let prim = primitives::detect_primitive(&shape);
        assert!(matches!(
            prim,
            Some(primitives::DetectedPrimitive::Circle { .. })
        ));
    }

    #[test]
    fn aa_transition_halo_is_snapped_to_endpoints() {
        // Izquierda morada (#9c6dad), 1 px de halo rosa intermedio, derecha blanca (#fdfdfb)
        let w = 9u32;
        let h = 5u32;
        let mut pixels = Vec::with_capacity((w * h * 4) as usize);
        for _y in 0..h {
            for x in 0..w {
                if x < 4 {
                    pixels.extend_from_slice(&[156, 109, 173, 255]); // morado
                } else if x == 4 {
                    pixels.extend_from_slice(&[206, 182, 214, 255]); // halo AA intermedio
                } else {
                    pixels.extend_from_slice(&[253, 253, 251, 255]); // blanco
                }
            }
        }
        let img = ColorImage::from_rgba(w, h, pixels).unwrap();
        let map = segment::segment_color(&img, 0.03, 0, 128);
        let purple_lbl = map.label_at(1, 2);
        let white_lbl = map.label_at(7, 2);
        let halo_lbl = map.label_at(4, 2);
        assert!(
            halo_lbl == purple_lbl || halo_lbl == white_lbl,
            "El halo AA debía fusionarse con morado o blanco"
        );
    }

    #[test]
    fn automatic_palette_merges_near_whites_but_keeps_foreground() {
        let mut map = LabelMap {
            width: 12,
            height: 5,
            labels: (0..60).map(|i| (i % 12) / 4).collect(),
            colors: vec![
                Color::new(255, 255, 255, 255),
                Color::new(251, 251, 251, 255),
                Color::new(25, 30, 55, 255),
            ],
        };
        colorfit::fit_palette(&mut map, 16, true, false);
        assert_eq!(map.colors.len(), 2);
        assert_eq!(map.labels[0], map.labels[4]);
        assert_ne!(map.labels[0], map.labels[8]);
    }

    #[test]
    fn thin_line_takes_nearest_color_instead_of_first_center() {
        let mut map = LabelMap {
            width: 12,
            height: 6,
            labels: (0..72)
                .map(|i| match i % 12 {
                    0..7 => 0,
                    7 => 1,
                    _ => 2,
                })
                .collect(),
            colors: vec![
                Color::new(255, 255, 255, 255),
                Color::new(12, 15, 20, 255),
                Color::new(8, 10, 12, 255),
            ],
        };
        colorfit::quantize_label_map(&mut map, 2);
        assert_eq!(map.labels[7], map.labels[8]);
        assert_ne!(map.labels[7], map.labels[0]);
    }

    #[test]
    fn white_background_removal_keeps_enclosed_white() {
        let mut img = ColorImage::from_rgba(7, 7, vec![255; 7 * 7 * 4]).unwrap();
        for i in 0..49 {
            if (1..=5).contains(&(i % 7)) && (1..=5).contains(&(i / 7)) && i != 24 {
                img.pixels[i * 4..i * 4 + 3].fill(0);
            }
        }
        assert!(background::remove_background(&mut img, 128, 0.06));
        assert_eq!(img.get_pixel(0, 0).a, 0);
        assert_eq!(img.get_pixel(3, 3).a, 255);
        assert_eq!(img.get_pixel(3, 2).a, 255);
        let mut solid = ColorImage::from_rgba(4, 4, vec![255; 64]).unwrap();
        assert!(!background::remove_background(&mut solid, 128, 0.06));
        assert!(solid.pixels.iter().all(|&x| x == 255));
    }

    #[test]
    fn layered_svg_paints_ancestors_before_children() {
        let img = ColorImage::from_rgba(10, 10, vec![255; 400]).unwrap();
        let mut doc = Config::default().run(&img).unwrap();
        let mut child = doc.shapes[0].clone();
        child.level = 1;
        doc.shapes.insert(0, child);
        for mode in [LayerMode::Color, LayerMode::Shape] {
            let layers = build_layers(&doc, mode, 0.06);
            assert_eq!(layers.len(), 2);
            assert_eq!(layers[0].shape_indices, vec![1]);
            assert_eq!(layers[1].shape_indices, vec![0]);
        }
    }

    #[test]
    fn spline_keeps_right_angles_and_pixel_removes_collinear_vertices() {
        let img = ColorImage::from_rgba(120, 40, vec![255; 120 * 40 * 4]).unwrap();
        for preset in [Preset::Logo, Preset::PixelArt] {
            let doc = Config::from_preset(preset).run(&img).unwrap();
            let cmds = &doc.shapes[0].subpaths[0];
            assert_eq!(cmds.len(), 6);
            for point in cmds.iter().filter_map(|cmd| match cmd {
                ir::PathCmd::CubicTo(_, _, p) | ir::PathCmd::LineTo(p) => Some(p),
                _ => None,
            }) {
                assert!(point.x == 0.0 || point.x == 120.0);
                assert!(point.y == 0.0 || point.y == 40.0);
            }
        }
    }

    #[test]
    fn invalid_dimensions_do_not_wrap() {
        assert!(ColorImage::from_rgba(u32::MAX, u32::MAX, vec![]).is_err());
    }
}
