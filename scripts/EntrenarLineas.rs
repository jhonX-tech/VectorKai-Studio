//! rustc --edition=2021 -O scripts/EntrenarLineas.rs -o target/lineas.exe
//! target/lineas.exe target/line_model.rs
use std::{fmt::Write, fs};
mod ir {
    #[derive(Clone, Copy)]
    pub struct PointF64 {
        pub x: f64,
        pub y: f64,
    }
    impl PointF64 {
        pub fn dist_sq(self, b: Self) -> f64 {
            (self.x - b.x).powi(2) + (self.y - b.y).powi(2)
        }
    }
}
#[path = "../crates/vectorkai-core/src/line_features.rs"]
mod line_features;
use ir::PointF64;
use line_features::{features, DIM};

struct Rand(u64);
impl Rand {
    fn u(&mut self) -> f64 {
        self.0 ^= self.0 << 13;
        self.0 ^= self.0 >> 7;
        self.0 ^= self.0 << 17;
        (self.0 >> 11) as f64 / (1u64 << 53) as f64
    }
}
#[derive(Clone, Copy)]
struct Row {
    x: [f64; DIM],
    line: bool,
}
fn data(seed: u64, n: usize) -> Vec<Row> {
    let mut r = Rand(seed);
    let mut rows = Vec::new();
    while rows.len() < n {
        let line = rows.len() % 2 == 0;
        let count = 33 + (r.u().powi(2) * 245.) as usize;
        let slope = r.u() * 0.99;
        let intercept = r.u();
        let kind = (r.u() * 5.) as usize;
        let bend = if line {
            0.
        } else {
            (0.45 + 1.8 * r.u()) * if r.u() < 0.5 { -1. } else { 1. }
        };
        let apex = 0.15 + 0.7 * r.u();
        let noise = 0.18 * r.u();
        let raster = r.u() < 0.78;
        let mut pts = Vec::new();
        let mut prev = 0.;
        for i in 0..=count {
            let t = i as f64 / count as f64;
            let profile = match kind {
                0 => 4. * t * (1. - t),
                1 => (t / apex).min((1. - t) / (1. - apex)),
                2 => (std::f64::consts::TAU * t).sin(),
                3 => (1. - (t - apex).abs() * 8.).max(0.),
                _ => (t * std::f64::consts::PI).sin(),
            };
            let y = intercept + i as f64 * slope + bend * profile + noise * (2. * r.u() - 1.);
            let y = if raster { y.round() } else { y };
            if raster && i != 0 && y != prev {
                pts.push(PointF64 {
                    x: i as f64,
                    y: prev,
                });
            }
            pts.push(PointF64 { x: i as f64, y });
            prev = y;
        }
        if r.u() < 0.5 {
            pts.reverse();
        }
        if let Some(x) = features(&pts) {
            if x[0] > 0.54 {
                rows.push(Row { x, line });
            }
        }
    }
    rows
}
#[derive(Default, Clone, Copy)]
struct Node {
    axis: usize,
    split: f64,
    left: usize,
    right: usize,
    yes: bool,
}
fn impurity(pos: usize, n: usize) -> f64 {
    let a = pos as f64;
    let b = (n - pos) as f64 * 5.;
    a * b / (a + b)
}
fn train(rows: &mut [Row], level: u8, nodes: &mut Vec<Node>) -> usize {
    let i = nodes.len();
    let n = rows.len();
    let pos = rows.iter().filter(|r| r.line).count();
    nodes.push(Node {
        yes: pos * 100 >= n * 99,
        ..Node::default()
    });
    if level == 0 || n < 64 || pos == n || pos == 0 {
        return i;
    }
    let mut best = impurity(pos, n);
    let mut choice = None;
    for axis in 0..DIM {
        rows.sort_unstable_by(|a, b| a.x[axis].total_cmp(&b.x[axis]));
        let mut count = 0;
        for j in 1..n {
            count += usize::from(rows[j - 1].line);
            if j < 32 || n - j < 32 || rows[j - 1].x[axis] == rows[j].x[axis] {
                continue;
            }
            let score = impurity(count, j) + impurity(pos - count, n - j);
            if score < best {
                best = score;
                choice = Some((axis, (rows[j - 1].x[axis] + rows[j].x[axis]) / 2.));
            }
        }
    }
    if let Some((axis, split)) = choice {
        rows.sort_unstable_by(|a, b| a.x[axis].total_cmp(&b.x[axis]));
        let j = rows.partition_point(|r| r.x[axis] < split);
        let (l, r) = rows.split_at_mut(j);
        let left = train(l, level - 1, nodes);
        let right = train(r, level - 1, nodes);
        nodes[i] = Node {
            axis,
            split,
            left,
            right,
            yes: false,
        };
    }
    i
}
fn predict(x: &[f64; DIM], nodes: &[Node]) -> bool {
    let mut i = 0;
    loop {
        let n = nodes[i];
        if n.left == 0 {
            return n.yes;
        }
        i = if x[n.axis] < n.split { n.left } else { n.right };
    }
}
fn main() {
    let mut train_data = data(510031, 32000);
    let mut tree = Vec::new();
    train(&mut train_data, 8, &mut tree);
    let holdout = data(908197, 8000);
    println!(
        "Entrenamiento {}. Prueba independiente {}. Nodos {}.",
        train_data.len(),
        holdout.len(),
        tree.len()
    );
    for mode in 0..3 {
        let mut hit = 0;
        let mut error = 0;
        for r in &holdout {
            let old = r.x[0] <= 0.9 * 0.72;
            let learned = predict(&r.x, &tree);
            if match mode {
                0 => old,
                1 => learned,
                _ => old || (learned && r.x[0] <= 1.26),
            } {
                if r.line {
                    hit += 1;
                } else {
                    error += 1;
                }
            }
        }
        println!(
            "{}: rectas {hit}/4000, no rectas aceptadas {error}/4000",
            ["Anterior", "Modelo aislado", "Integrado eps=0.9"][mode]
        );
    }
    let mut src=String::from("// Generado por scripts/EntrenarLineas.rs. No editar a mano.\n#[rustfmt::skip]\nconst TREE: &[(usize,f64,usize,usize,bool)] = &[\n");
    for n in tree {
        writeln!(
            src,
            "    ({},{:?},{},{},{}),",
            n.axis, n.split, n.left, n.right, n.yes
        )
        .unwrap();
    }
    src.push_str("];\npub fn straight(x: &[f64; 7]) -> bool {\n    let mut i = 0;\n    loop {\n        let (axis, split, left, right, yes) = TREE[i];\n        if left == 0 {\n            return yes;\n        }\n        i = if x[axis] < split { left } else { right };\n    }\n}\n");
    fs::write(std::env::args().nth(1).expect("Ruta del modelo"), src).unwrap();
}
