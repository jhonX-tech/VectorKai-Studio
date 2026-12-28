mod centerline;
mod preferences;
use std::env;
use std::fs;
use std::path::{Path, PathBuf};
use std::process;
use std::time::Instant;

use vectorkai_core::{build_layers, ColorImage, Config, FitMode, LayerMode, Layout, Preset};

fn print_usage() {
    eprintln!(
        r#"VectorKai v{} — Vectorizador raster -> SVG (OKLab + Mosaic/Stacked + Capas)

Uso:
  vectorkai-cli <entrada> [salida.svg] [opciones]

Opciones:
  --preset <auto|logo|poster|photo|pixel|binary>   Perfil (por defecto: logo)
  --layout <mosaic|stacked>                   Estrategia de composición (stacked = jerárquico sin stroke)
  --levels <N>                                Niveles jerárquicos en stacked (por defecto: 3)
  --level-ratio <F>                           Factor entre niveles stacked (por defecto: 2.0)
  --redundancy-eps <F>                        Umbral OKLab de poda frente al ancestro emitido
  --mode <pixel|polygon|spline>               Modo de ajuste de curvas
  --layers <color|shape|flat>                 Organización en capas SVG (por defecto: color)
  --colors <auto|N>                           Paleta automática o límite (0 = sin cuantizar)
  --binary-threshold <0..255>                 Corte de luminancia del modo binario
  --centerline                                Eje de trazos, salida SVG sin relleno
  --invert-ink                                Líneas claras sobre fondo oscuro con --centerline
  --editable                                  Objetos independientes y degradados para edición
  --remove-background                         Quitar fondo uniforme conectado al borde
  --threshold <0.005..0.30>                    Umbral OKLab lineal
  --speckle <N>                               Mínimo de píxeles por región
  --epsilon <float>                           Tolerancia Douglas-Peucker (px)
  --smooth <N>                                Iteraciones Chaikin (modo spline)
  --precision <N>                             Decimales en SVG
  -h, --help                                  Mostrar esta ayuda

Sin destino explícito se conserva cualquier SVG existente.
Indicar una ruta de salida explícita permite reemplazar ese archivo.
Tip: también podés arrastrar y soltar una imagen directamente sobre VectorKai.exe.
"#,
        env!("CARGO_PKG_VERSION")
    );
}

fn default_output_path(input: &Path) -> PathBuf {
    input.with_extension("svg")
}

fn run() -> Result<(), String> {
    let args: Vec<String> = env::args().skip(1).collect();
    if args.is_empty() || args.iter().any(|a| a == "-h" || a == "--help") {
        print_usage();
        return Ok(());
    }

    let mut input: Option<PathBuf> = None;
    let mut output: Option<PathBuf> = None;
    let mut preset = Some(Preset::Logo);
    let mut layout_override: Option<Layout> = None;
    let mut levels_override: Option<usize> = None;
    let mut ratio_override: Option<f64> = None;
    let mut red_eps_override: Option<f64> = None;
    let mut mode_override: Option<FitMode> = None;
    let mut layers_override: Option<LayerMode> = None;
    let mut colors_override: Option<usize> = None;
    let mut thresh_override: Option<f64> = None;
    let mut speckle_override: Option<usize> = None;
    let mut eps_override: Option<f64> = None;
    let mut smooth_override: Option<usize> = None;
    let mut precision_override: Option<usize> = None;

    let mut center = false;
    let mut invert = false;
    let mut binary_threshold: Option<u8> = None;
    let mut auto_palette = false;
    let mut editable = false;
    let mut remove_background = false;
    let mut source_preview: Option<PathBuf> = None;
    let mut preferences: Option<PathBuf> = None;
    let mut i = 0;
    while i < args.len() {
        match args[i].as_str() {
            "--preset" => {
                i += 1;
                let v = args.get(i).ok_or("Falta valor para --preset")?;
                preset = match v.to_lowercase().as_str() {
                    "auto" => None,
                    "logo" => Some(Preset::Logo),
                    "poster" => Some(Preset::Poster),
                    "photo" | "foto" => Some(Preset::Photo),
                    "pixel" | "pixelart" => Some(Preset::PixelArt),
                    "binary" | "bn" | "bw" => Some(Preset::Binary),
                    _ => return Err(format!("Preset desconocido: {}", v)),
                };
            }
            "--layout" => {
                i += 1;
                let v = args.get(i).ok_or("Falta valor para --layout")?;
                layout_override = Some(match v.to_lowercase().as_str() {
                    "mosaic" | "cutout" => Layout::Mosaic,
                    "stacked" | "apilado" => Layout::Stacked,
                    _ => return Err(format!("Layout desconocido: {}", v)),
                });
            }
            "--levels" => {
                i += 1;
                let v = args.get(i).ok_or("Falta valor para --levels")?;
                levels_override = Some(
                    v.parse::<usize>()
                        .map_err(|_| format!("Número inválido: {}", v))?,
                );
            }
            "--level-ratio" => {
                i += 1;
                let v = args.get(i).ok_or("Falta valor para --level-ratio")?;
                ratio_override = Some(
                    v.parse::<f64>()
                        .map_err(|_| format!("Decimal inválido: {}", v))?,
                );
            }
            "--redundancy-eps" => {
                i += 1;
                let v = args.get(i).ok_or("Falta valor para --redundancy-eps")?;
                red_eps_override = Some(
                    v.parse::<f64>()
                        .map_err(|_| format!("Decimal inválido: {}", v))?,
                );
            }
            "--mode" => {
                i += 1;
                let v = args.get(i).ok_or("Falta valor para --mode")?;
                mode_override = Some(match v.to_lowercase().as_str() {
                    "pixel" => FitMode::Pixel,
                    "polygon" => FitMode::Polygon,
                    "spline" => FitMode::Spline,
                    _ => return Err(format!("Modo desconocido: {}", v)),
                });
            }
            "--layers" => {
                i += 1;
                let v = args.get(i).ok_or("Falta valor para --layers")?;
                layers_override = Some(match v.to_lowercase().as_str() {
                    "color" | "colores" => LayerMode::Color,
                    "shape" | "forma" | "formas" => LayerMode::Shape,
                    "flat" | "plano" => LayerMode::Flat,
                    _ => return Err(format!("Modo de capas desconocido: {}", v)),
                });
            }
            "--colors" => {
                i += 1;
                let v = args.get(i).ok_or("Falta valor para --colors")?;
                auto_palette = v == "auto";
                colors_override = Some(if auto_palette {
                    16
                } else {
                    v.parse::<usize>()
                        .map_err(|_| format!("Número inválido: {}", v))?
                });
            }
            "--binary-threshold" => {
                i += 1;
                binary_threshold = Some(
                    args.get(i)
                        .ok_or("Falta el umbral binario")?
                        .parse()
                        .map_err(|_| "Se espera un umbral entre 0 y 255")?,
                );
            }
            "--centerline" => center = true,
            "--invert-ink" => invert = true,
            "--editable" => editable = true,
            "--remove-background" => {
                remove_background = true;
            }
            "--preferences" => {
                i += 1;
                preferences = Some(PathBuf::from(args.get(i).ok_or("Falta la memoria local")?));
            }
            "--source-preview" => {
                i += 1;
                source_preview = Some(PathBuf::from(
                    args.get(i).ok_or("Falta la ruta del PNG de referencia")?,
                ));
            }
            "--threshold" => {
                i += 1;
                let v = args.get(i).ok_or("Falta valor para --threshold")?;
                thresh_override = Some(
                    v.parse::<f64>()
                        .map_err(|_| format!("Decimal inválido: {}", v))?,
                );
            }
            "--speckle" => {
                i += 1;
                let v = args.get(i).ok_or("Falta valor para --speckle")?;
                speckle_override = Some(
                    v.parse::<usize>()
                        .map_err(|_| format!("Número inválido: {}", v))?,
                );
            }
            "--epsilon" => {
                i += 1;
                let v = args.get(i).ok_or("Falta valor para --epsilon")?;
                eps_override = Some(
                    v.parse::<f64>()
                        .map_err(|_| format!("Decimal inválido: {}", v))?,
                );
            }
            "--smooth" => {
                i += 1;
                let v = args.get(i).ok_or("Falta valor para --smooth")?;
                smooth_override = Some(
                    v.parse::<usize>()
                        .map_err(|_| format!("Número inválido: {}", v))?,
                );
            }
            "--precision" => {
                i += 1;
                let v = args.get(i).ok_or("Falta valor para --precision")?;
                precision_override = Some(
                    v.parse::<usize>()
                        .map_err(|_| format!("Número inválido: {}", v))?,
                );
            }
            flag if flag.starts_with('-') => {
                return Err(format!("Opción desconocida: {}", flag));
            }
            pos => {
                if input.is_none() {
                    input = Some(PathBuf::from(pos));
                } else if output.is_none() {
                    output = Some(PathBuf::from(pos));
                } else {
                    return Err(format!("Argumento posicional extra: {}", pos));
                }
            }
        }
        i += 1;
    }

    let input_path = input.ok_or("Debés indicar una imagen de entrada.")?;
    if invert && !center {
        return Err("--invert-ink requiere --centerline".into());
    }
    let implicit = output.is_none();
    let output_path = output.unwrap_or_else(|| default_output_path(&input_path));
    if implicit && output_path.exists() {
        return Err(format!(
            "Ya existe '{}'. Elige otra salida.",
            output_path.display()
        ));
    }

    if output_path
        .extension()
        .is_none_or(|ext| !ext.eq_ignore_ascii_case("svg"))
    {
        return Err("La salida debe terminar en .svg".into());
    }
    if let Some(preview) = &source_preview {
        if preview.exists()
            || preview
                .extension()
                .is_none_or(|ext| !ext.eq_ignore_ascii_case("png"))
        {
            return Err("La vista de referencia requiere una ruta PNG nueva.".into());
        }
    }
    let configure = |mut cfg: Config| -> Result<Config, String> {
        if let Some(t) = binary_threshold {
            cfg.binary_threshold = t;
        }
        if let Some(ly) = layout_override {
            cfg.layout = ly;
        }
        if let Some(lv) = levels_override {
            cfg.levels = lv;
        }
        if let Some(rt) = ratio_override {
            cfg.level_ratio = rt;
        }
        if let Some(re) = red_eps_override {
            cfg.redundancy_eps = Some(re);
        }
        if let Some(m) = mode_override {
            cfg.fit.mode = m;
        }
        if let Some(l) = layers_override {
            cfg.svg.layer_mode = l;
        }
        if let Some(c) = colors_override {
            cfg.max_colors = c;
            cfg.auto_palette = auto_palette;
        }
        if let Some(t) = thresh_override {
            cfg.color_threshold = t;
        }
        if let Some(s) = speckle_override {
            cfg.filter_speckle = s;
        }
        if let Some(e) = eps_override {
            cfg.fit.epsilon = e;
        }
        if let Some(sm) = smooth_override {
            cfg.fit.smooth_iterations = sm;
        }
        if let Some(p) = precision_override {
            cfg.svg.precision = p;
        }

        if !(1..=8).contains(&cfg.levels) || cfg.fit.smooth_iterations > 6 || cfg.svg.precision > 10
        {
            return Err("Usa 1 a 8 niveles, 0 a 6 suavizados y 0 a 10 decimales.".into());
        }
        if !(0.0..=1.0).contains(&cfg.color_threshold)
            || !(1.0..=16.0).contains(&cfg.level_ratio)
            || cfg
                .redundancy_eps
                .is_some_and(|v| !v.is_finite() || v < 0.0)
            || !cfg.fit.epsilon.is_finite()
            || cfg.fit.epsilon < 0.0
        {
            return Err("Parámetros de vectorización fuera de rango.".into());
        }
        Ok(cfg)
    };
    // Validar los ajustes explícitos antes de leer o crear archivos.
    let mut cfg = configure(Config::from_preset(preset.unwrap_or(Preset::Logo)))?;
    let t0 = Instant::now();
    let reader = image::ImageReader::open(&input_path)
        .map_err(|e| format!("No se pudo abrir '{}': {}", input_path.display(), e))?
        .with_guessed_format()
        .map_err(|e| format!("Formato no reconocido en '{}': {}", input_path.display(), e))?;
    let mut decoder = reader
        .into_decoder()
        .map_err(|e| format!("No se pudo decodificar '{}': {}", input_path.display(), e))?;
    let orientation = image::ImageDecoder::orientation(&mut decoder)
        .unwrap_or(image::metadata::Orientation::NoTransforms);
    let mut dyn_img = image::DynamicImage::from_decoder(decoder)
        .map_err(|e| format!("Error leyendo píxeles de '{}': {}", input_path.display(), e))?;
    dyn_img.apply_orientation(orientation);
    if let Some(preview) = source_preview {
        dyn_img
            .save_with_format(preview, image::ImageFormat::Png)
            .map_err(|e| e.to_string())?;
    }
    let rgba = dyn_img.into_rgba8();
    let (w, h) = rgba.dimensions();
    let img = ColorImage::from_rgba(w, h, rgba.into_raw()).map_err(|e| e.to_string())?;

    if center {
        let data = centerline::svg(&img, binary_threshold.unwrap_or(128), invert)?;
        use std::io::Write;
        let mut output = fs::File::create_new(&output_path)
            .map_err(|e| format!("Elige otro destino SVG: {e}"))?;
        output
            .write_all(data.as_bytes())
            .map_err(|e| e.to_string())?;
        println!("Centerline | {}", data.matches("<path ").count());
        return Ok(());
    }
    let mut detected = None;
    let mut example = None;
    let mut learned = None;
    if let Some(path) = preferences {
        let data = vectorkai_core::auto::analyze(&img);
        let (base, base_cfg) = vectorkai_core::auto::recommend_from(&img, &data);
        let sample = preferences::Sample::new(&img, base, data.features);
        if let Some(manual) = preset {
            example = Some(sample.record(manual, &cfg));
        } else if let Some((source, chosen, custom)) = sample.nearest(&path) {
            learned = Some(source);
            detected = Some(chosen);
            cfg = configure(custom)?;
        } else {
            detected = Some(base);
            cfg = configure(base_cfg)?;
        }
    } else if preset.is_none() {
        let (kind, base) = vectorkai_core::auto::recommend(&img);
        detected = Some(kind);
        cfg = configure(base)?;
    }
    let artwork = if editable && detected.or(preset) != Some(Preset::Photo) {
        vectorkai_core::editable::trace(&img, &cfg, remove_background)
    } else {
        None
    };
    let (svg, layers, shapes_count, removed, gradient_count) = if let Some(output) = artwork {
        let count = output.layers.len();
        (
            output.svg,
            output.layers,
            count,
            output.removed,
            Some(output.gradients),
        )
    } else {
        let (doc, removed) = cfg
            .run_with_background(&img, remove_background)
            .map_err(|e| e.to_string())?;
        let shapes_count = doc.shapes.len();
        let svg_opts = cfg.effective_svg_options();
        let layers = build_layers(&doc, svg_opts.layer_mode, svg_opts.layer_color_threshold);
        let svg = vectorkai_core::svg::write_svg_with_layers(&doc, svg_opts, &layers);

        (svg, layers, shapes_count, removed, None)
    };
    let saved = if implicit {
        use std::io::Write;
        fs::File::create_new(&output_path).and_then(|mut file| file.write_all(svg.as_bytes()))
    } else {
        fs::write(&output_path, &svg)
    };
    saved.map_err(|e| format!("No se pudo guardar '{}': {}", output_path.display(), e))?;

    let elapsed_ms = t0.elapsed().as_millis();
    let layout_name = match cfg.layout {
        Layout::Mosaic => "mosaic",
        Layout::Stacked => "stacked",
    };
    println!(
        "VectorKai v{} OK [{}] | {}x{} -> {} formas en {} capas | {:.2} KB | {} ms",
        env!("CARGO_PKG_VERSION"),
        layout_name,
        w,
        h,
        shapes_count,
        layers.len(),
        svg.len() as f64 / 1024.0,
        elapsed_ms
    );
    if let Some(n) = gradient_count {
        println!("Editable | {n}");
    } else if editable {
        println!("Editable | classic");
    }
    if let Some(kind) = detected {
        println!(
            "Auto | {}",
            preferences::settings(kind, &cfg).replace(' ', " | ")
        );
    }
    if let Some(row) = example {
        println!("VK_SAMPLE {row}");
    }
    if let Some(source) = learned {
        println!("VK_MEMORY {source}");
    }
    if remove_background {
        println!(
            "{}",
            if removed {
                "Fondo eliminado"
            } else {
                "Fondo conservado"
            }
        );
    }
    for layer in &layers {
        println!(
            "  - [{}] {} ({} forma{})",
            layer.id,
            layer.label,
            layer.shape_indices.len(),
            if layer.shape_indices.len() == 1 {
                ""
            } else {
                "s"
            }
        );
    }
    println!("Salida: {}", output_path.display());
    Ok(())
}

fn main() {
    if let Err(err) = run() {
        eprintln!("Error: {}", err);
        process::exit(1);
    }
}
