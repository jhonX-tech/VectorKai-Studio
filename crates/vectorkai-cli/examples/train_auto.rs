//! Entrenador reproducible del selector de perfil, sin red ni dependencias adicionales.
//! cargo run --release -p vectorkai-cli --example train_auto -- [carpeta_de_muestras]
use std::{fmt::Write, path::Path};
use vectorkai_core::{
    auto::{analyze, distance, Features},
    ColorImage, Preset,
};

const CLASSES: [(Preset, &str); 5] = [
    (Preset::Logo, "logo"),
    (Preset::Poster, "poster"),
    (Preset::Photo, "photo"),
    (Preset::PixelArt, "pixel"),
    (Preset::Binary, "binary"),
];
const TRAIN: usize = 160;
const VALIDATE: usize = 40;
const CENTERS: usize = 10;

struct Rng(u32);
impl Rng {
    fn number(&mut self, n: u32) -> u32 {
        self.0 = self.0.wrapping_mul(1664525).wrapping_add(1013904223);
        (self.0 >> 8) % n
    }
    fn rgb(&mut self) -> [u8; 3] {
        [
            self.number(256) as u8,
            self.number(256) as u8,
            self.number(256) as u8,
        ]
    }
}

fn mix(a: [u8; 3], b: [u8; 3], t: f64) -> [u8; 3] {
    std::array::from_fn(|i| (a[i] as f64 * (1. - t) + b[i] as f64 * t).round() as u8)
}

// Dibujos planos con bordes duros o suavizados, trazos monocromos,
// píxeles en cuadrícula, carteles con bandas y texturas continuas.
fn synthetic(kind: Preset, seed: u32) -> ColorImage {
    let mut rng = Rng(seed);
    let size = 48 + rng.number(114);
    let cell = 1 + rng.number(7);
    let colors = 3 + rng.number(10);
    let bg = if rng.number(2) == 0 {
        [255; 3]
    } else {
        rng.rgb()
    };
    let palette: Vec<_> = (0..colors).map(|_| rng.rgb()).collect();
    let blocks: Vec<_> = (0..(size / cell + 1).pow(2))
        .map(|_| rng.number(colors) as usize)
        .collect();
    let circles: Vec<_> = (0..2 + rng.number(9))
        .map(|_| {
            (
                rng.number(size) as f64,
                rng.number(size) as f64,
                (size / (4 + rng.number(9))) as f64,
                rng.rgb(),
            )
        })
        .collect();
    let softness = [0., 0.8, 1.6, 2.4][rng.number(4) as usize];
    let levels = [4., 9., 16., 255.][rng.number(4) as usize];
    let noise = match kind {
        Preset::Logo => [0, 0, 1, 3, 6][rng.number(5) as usize],
        Preset::Photo => 4 + rng.number(30),
        Preset::Binary => rng.number(5),
        _ => 0,
    };
    let mono = kind == Preset::Photo && rng.number(5) == 0;
    let mut bytes = Vec::new();
    for y in 0..size {
        for x in 0..size {
            let u = x as f64 / size as f64;
            let v = y as f64 / size as f64;
            let mut p = match kind {
                Preset::PixelArt => {
                    palette[blocks[(x / cell + y / cell * (size / cell + 1)) as usize]]
                }
                Preset::Binary => [249; 3],
                Preset::Logo => bg,
                Preset::Poster => mix(
                    palette[0],
                    palette[1],
                    ((0.66 * u + 0.34 * v) * levels).round() / levels,
                ),
                Preset::Photo => {
                    let waves =
                        0.5 + 0.22 * (u * 19. + v * 7.).sin() + 0.22 * (v * 26. - u * 9.).cos();
                    mix(
                        mix(palette[0], palette[1], u),
                        mix(palette[2], bg, v),
                        waves,
                    )
                }
            };
            if kind != Preset::PixelArt {
                for &(cx, cy, r, c) in &circles {
                    let d = ((x as f64 - cx).powi(2) + (y as f64 - cy).powi(2)).sqrt();
                    let depth = if kind == Preset::Binary {
                        (r * 0.22).max(1.) - (d - r).abs()
                    } else {
                        r - d
                    };
                    if depth < -softness {
                        continue;
                    }
                    let a = if softness > 0. {
                        (0.5 + depth / softness).clamp(0., 1.)
                    } else {
                        1.
                    };
                    let fill = match kind {
                        Preset::Binary => [11; 3],
                        Preset::Photo => mix(c, p, 0.4 + 0.6 * (d / r).min(1.)),
                        Preset::Poster if levels > 10. => mix(c, bg, 0.45 * (d / r).min(1.)),
                        _ => c,
                    };
                    p = mix(p, fill, a);
                }
            }
            if noise != 0 {
                let jitter =
                    |v: u8, t: u32| (v as i32 + t as i32 - noise as i32).clamp(0, 255) as u8;
                for channel in &mut p {
                    *channel = jitter(*channel, rng.number(noise * 2 + 1));
                }
            }
            if mono {
                p = [p[1]; 3];
            }
            bytes.extend_from_slice(&[p[0], p[1], p[2], 255]);
        }
    }
    ColorImage::from_rgba(size, size, bytes).unwrap()
}

// k-medias por clase con semillas de máxima distancia. No se mezclan
// muestras de validación con las de entrenamiento.
fn fit(rows: &[Features], limit: usize) -> Vec<Features> {
    let mut centers = vec![rows[0]];
    let nearest = |x: &Features, c: &[Features]| {
        c.iter()
            .map(|p| distance(x, p))
            .fold(f64::INFINITY, f64::min)
    };
    while centers.len() < limit {
        let next = rows
            .iter()
            .max_by(|a, b| nearest(a, &centers).total_cmp(&nearest(b, &centers)))
            .unwrap();
        if nearest(next, &centers) < 1e-12 {
            break;
        }
        centers.push(*next);
    }
    for _ in 0..32 {
        let mut counts = vec![0; centers.len()];
        let mut sums = vec![[0.; 11]; centers.len()];
        for row in rows {
            let k = (0..centers.len())
                .min_by(|&a, &b| distance(row, &centers[a]).total_cmp(&distance(row, &centers[b])))
                .unwrap();
            counts[k] += 1;
            for (sum, x) in sums[k].iter_mut().zip(row) {
                *sum += x;
            }
        }
        let mut done = true;
        for (k, c) in centers.iter_mut().enumerate() {
            if counts[k] > 0 {
                let updated = sums[k].map(|x| x / counts[k] as f64);
                done &= distance(c, &updated) < 1e-14;
                *c = updated;
            }
        }
        if done {
            break;
        }
    }
    centers
}

fn main() {
    let mut args = std::env::args_os().skip(1);
    let mut folder = None;
    let mut designs = None;
    while let Some(path) = args.next() {
        if path == "--designs" {
            designs = Some(args.next().expect("Se requiere la carpeta de diseños"));
        } else {
            folder = Some(path);
        }
    }
    let mut calibration = Vec::new();
    let mut graphics = Vec::new();
    let mut prototypes = Vec::new();
    let mut held_out = Vec::new();
    for (kind, name) in CLASSES {
        let mut train = Vec::new();
        let mut extra = Vec::new();
        let mut shadows = Vec::new();
        let mut custom = Vec::new();
        let mut shapes = Vec::new();
        for i in 0..TRAIN + VALIDATE {
            let features = analyze(&synthetic(kind, (i as u32 + 1) * 7391));
            if i < TRAIN {
                train.push(features.features);
            } else {
                held_out.push((kind, features));
            }
        }
        // Rampas de dos ejes sin márgenes. A diferencia de una foto, tienen
        // muchos tonos pero apenas textura. Solo se usan para entrenamiento.
        if kind == Preset::Poster {
            for i in 0..32 {
                let mut rng = Rng(593_781 + i * 10927);
                let side = 128 + rng.number(160);
                let corners = [rng.rgb(), rng.rgb(), rng.rgb(), rng.rgb()];
                let mut pixels = Vec::new();
                for y in 0..side {
                    let v = y as f64 / (side - 1) as f64;
                    let a = mix(corners[0], corners[1], v);
                    let b = mix(corners[2], corners[3], v);
                    for x in 0..side {
                        pixels.extend_from_slice(&mix(a, b, x as f64 / (side - 1) as f64));
                        pixels.push(255);
                    }
                }
                train.push(analyze(&ColorImage::from_rgba(side, side, pixels).unwrap()).features);
            }
        }
        if let Some(root) = &designs {
            for (label, bucket, gradient) in [
                (Preset::Logo, "texto", false),
                (Preset::Binary, "tinta", false),
                (Preset::Logo, "circulo", false),
                (Preset::Logo, "cuadrado", false),
                (Preset::Logo, "hexagono", false),
                (Preset::Poster, "lineal", true),
                (Preset::Poster, "radial", true),
                (Preset::Poster, "sombra", true),
            ] {
                if label != kind {
                    continue;
                }
                // Las pruebas finales 60..68 y 148..156 permanecen fuera del ajuste.
                for i in (0..60).chain(68..148) {
                    let file = Path::new(root).join(bucket).join(format!("{i:02}.png"));
                    let rgba = image::open(file)
                        .expect("Muestra de diseño ausente")
                        .into_rgba8();
                    let img = ColorImage::from_rgba(rgba.width(), rgba.height(), rgba.into_raw())
                        .unwrap();
                    let score = vectorkai_core::editable::gradient_score(&img);
                    let analysis = analyze(&img);
                    if bucket == "sombra" && (i < 48 || (68..132).contains(&i)) {
                        // Reservar representación para sombras sutiles, sin mezclar su centro con las rampas saturadas.
                        shadows.push(analysis.features);
                    }
                    if (68..132).contains(&i) {
                        calibration.push((score, gradient));
                        extra.push(analysis.features);
                    } else if i < 48 {
                        calibration.push((score, gradient));
                        train.push(analysis.features);
                    } else {
                        graphics.push((label, bucket, gradient, score, analysis));
                    }
                }
            }
        }
        if let Some(root) = &designs {
            for (bucket, gradient) in [
                ("triangulo", false),
                ("triangulo-lineal", true),
                ("triangulo-radial", true),
                ("circulo-plano", false),
                ("circulo-lineal", true),
                ("circulo-radial", true),
            ] {
                let expected = if gradient {
                    Preset::Poster
                } else {
                    Preset::Logo
                };
                if kind != expected {
                    continue;
                }
                // Los índices 64 a 95 se reservan para la comprobación con la CLI.
                for i in 0..64 {
                    let path = Path::new(root).join(bucket).join(format!("{i:02}.png"));
                    let pixels = image::open(path)
                        .expect("Falta una figura de la serie 0.4")
                        .into_rgba8();
                    let img =
                        ColorImage::from_rgba(pixels.width(), pixels.height(), pixels.into_raw())
                            .unwrap();
                    calibration.push((vectorkai_core::editable::gradient_score(&img), gradient));
                    shapes.push(analyze(&img).features);
                }
            }
        }
        if let Some(root) = &folder {
            let path = Path::new(root).join(name);
            if path.is_dir() {
                let mut paths: Vec<_> = path
                    .read_dir()
                    .unwrap()
                    .map(|p| p.unwrap().path())
                    .filter(|p| p.is_file())
                    .collect();
                paths.sort();
                for file in paths {
                    let rgba = image::open(&file)
                        .expect("No se pudo leer la muestra")
                        .into_rgba8();
                    let img = ColorImage::from_rgba(rgba.width(), rgba.height(), rgba.into_raw())
                        .unwrap();
                    custom.push(analyze(&img).features);
                }
            }
        }
        eprintln!(
            "{name}  {} muestras de entrenamiento",
            train.len() + extra.len() + custom.len() + shapes.len()
        );
        // Mantener los centroides base al ampliar el repertorio de diseños.
        let mut centers = fit(&train[..TRAIN], CENTERS);
        if train.len() > TRAIN {
            centers.extend(fit(&train[TRAIN..], CENTERS));
        }
        if !extra.is_empty() {
            centers.extend(fit(&extra, CENTERS));
        }
        if !shadows.is_empty() {
            centers.extend(fit(&shadows, CENTERS));
        }
        // Los ejemplos de usuario tienen sus propios centroides. Un lote pequeño
        // no debe desplazar los centros de diseño aprendidos con cientos de láminas.
        if !shapes.is_empty() {
            centers.extend(fit(&shapes, CENTERS));
        }
        if !custom.is_empty() {
            centers.extend(fit(&custom, CENTERS));
        }
        prototypes.extend(
            centers
                .into_iter()
                .map(|row| (kind, row.map(|v| (v * 1e6).round() / 1e6))),
        );
    }
    let mut out=String::from("// Generado por el ejemplo train_auto.\nuse crate::{auto::Features, Preset};\n\n#[allow(clippy::approx_constant)] // Medidas aprendidas.\n#[rustfmt::skip]\npub(super) const PROTOTYPES: &[(Preset, Features)] = &[\n");
    for (kind, values) in &prototypes {
        writeln!(&mut out, "    (Preset::{kind:?}, {values:?}),").unwrap();
    }
    out.push_str("];\n");
    // Buscar el umbral con menor coste, penalizando los falsos degradados.
    // Si hay empate, preferir el centro del intervalo de soluciones.
    let mut cut = 0.80;
    if !calibration.is_empty() {
        let loss = |v: i32| {
            calibration
                .iter()
                .map(|&(score, expected)| {
                    if (score >= v as f64 / 100.) == expected {
                        0
                    } else if expected {
                        1
                    } else {
                        4
                    }
                })
                .sum::<usize>()
        };
        let min = (60..=95).map(loss).min().unwrap();
        let good: Vec<_> = (60..=95).filter(|&v| loss(v) == min).collect();
        cut = good[good.len() / 2] as f64 / 100.;
        let hits = graphics.iter().filter(|g| (g.3 >= cut) == g.2).count();
        let profiles = graphics
            .iter()
            .filter(|g| g.4.predict(&prototypes) == g.0)
            .count();
        eprintln!(
            "Diseños: {} para entrenar. Gradiente {hits}/{}, umbral {cut:.2}, perfil {profiles}/{}",
            calibration.len(),
            graphics.len(),
            graphics.len()
        );
        for label in [
            "texto", "tinta", "circulo", "cuadrado", "hexagono", "lineal", "radial", "sombra",
        ] {
            let tests: Vec<_> = graphics.iter().filter(|g| g.1 == label).collect();
            eprintln!(
                "{label} gradiente {}/{} perfil {}/{}",
                tests.iter().filter(|g| (g.3 >= cut) == g.2).count(),
                tests.len(),
                tests
                    .iter()
                    .filter(|g| g.4.predict(&prototypes) == g.0)
                    .count(),
                tests.len()
            );
        }
    }
    writeln!(
        &mut out,
        "\npub(super) const MIN_GRADIENT_SCORE: f64 = {cut:.2};"
    )
    .unwrap();
    let mut correct = 0;
    for (kind, name) in CLASSES {
        let mut row = [0; 5];
        for (_, data) in held_out.iter().filter(|r| r.0 == kind) {
            let predicted = data.predict(&prototypes);
            row[CLASSES.iter().position(|p| p.0 == predicted).unwrap()] += 1;
            correct += usize::from(predicted == kind);
        }
        eprintln!("{name} {row:?}");
    }
    eprintln!("Validación sintética {correct}/{}", held_out.len());
    // Segundo conjunto con semillas independientes, reservado para la comprobación final.
    let mut hits = 0;
    for (kind, _) in CLASSES {
        for i in 0..50 {
            let data = analyze(&synthetic(kind, 83_000_011 + i * 103_003));
            hits += usize::from(kind == data.predict(&prototypes));
        }
    }
    eprintln!("Prueba sintética adicional {hits}/250");
    print!("{out}");
}
