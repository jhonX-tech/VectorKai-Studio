use image::{Rgb, RgbImage};
use std::fs;
use std::process::Command;

#[test]
fn implicit_destination_preserves_existing_artwork() {
    let dir = std::env::temp_dir().join(format!("Kai SVG {}", std::process::id()));
    fs::create_dir(&dir).unwrap();
    let image = dir.join("diseño.png");
    let svg = image.with_extension("svg");
    RgbImage::new(32, 32).save(&image).unwrap();
    let convert = || {
        Command::new(env!("CARGO_BIN_EXE_vectorkai-cli"))
            .arg(&image)
            .output()
            .unwrap()
    };
    assert!(convert().status.success());
    fs::write(&svg, "edición manual").unwrap();
    assert!(!convert().status.success());
    assert_eq!(fs::read_to_string(&svg).unwrap(), "edición manual");
    fs::remove_file(image).unwrap();
    fs::remove_file(svg).unwrap();
    fs::remove_dir(dir).unwrap();
}

#[test]
fn local_formats_round_trip_with_unicode_and_spaces() {
    let path = std::env::temp_dir().join(format!("VectorKai prueba ñ {}", std::process::id()));
    fs::create_dir(&path).unwrap();
    let raster = RgbImage::from_fn(60, 40, |x, y| {
        if (10..50).contains(&x) && (8..32).contains(&y) {
            Rgb([25, 80, 160])
        } else {
            Rgb([255, 255, 255])
        }
    });
    for ext in ["png", "jpg", "bmp", "webp"] {
        let input = path.join(format!("ilustración marca.{ext}"));
        let svg = path.join("algo.svg");
        let reference = path.join("referencia.png");
        raster.save(&input).unwrap();
        let bytes = fs::read(&input).unwrap();
        let result = Command::new(env!("CARGO_BIN_EXE_vectorkai-cli"))
            .arg(&input)
            .arg(&svg)
            .args([
                "--colors",
                "auto",
                "--remove-background",
                "--source-preview",
            ])
            .arg(&reference)
            .output()
            .unwrap();
        assert!(
            result.status.success(),
            "{ext}: {}",
            String::from_utf8_lossy(&result.stderr)
        );
        assert_eq!(bytes, fs::read(&input).unwrap());
        let data = fs::read_to_string(&svg).unwrap();
        assert!(
            data.contains("viewBox=\"0 0 60 40\"")
                && data.contains("<path")
                && !data.contains("<image")
        );
        assert_eq!(
            image::open(&reference).unwrap().to_rgb8().dimensions(),
            (60, 40)
        );
        fs::remove_file(input).unwrap();
        fs::remove_file(svg).unwrap();
        fs::remove_file(reference).unwrap();
    }
    fs::remove_dir(&path).unwrap();
}

#[test]
fn invalid_numeric_options_are_rejected_before_processing() {
    for (option, value) in [
        ("--threshold", "NaN"),
        ("--smooth", "500"),
        ("--levels", "0"),
        ("--binary-threshold", "256"),
    ] {
        let result = Command::new(env!("CARGO_BIN_EXE_vectorkai-cli"))
            .args(["test.png", "test.svg", option, value])
            .output()
            .unwrap();
        assert!(!result.status.success());
        assert!(!String::from_utf8_lossy(&result.stderr).contains("No se pudo abrir"));
    }
}

#[test]
fn automatic_profile_obeys_overrides_and_keeps_background_optional() {
    let path = std::env::temp_dir().join(format!("VectorKai auto {}", std::process::id()));
    fs::create_dir(&path).unwrap();
    let input = path.join("marca.png");
    let output = path.join("marca.svg");
    let img = RgbImage::from_fn(128, 128, |x, y| {
        if (24..104).contains(&x) && (24..104).contains(&y) {
            Rgb([80, 40, 165])
        } else {
            Rgb([255, 255, 255])
        }
    });
    img.save(&input).unwrap();
    let run = |flags: &[&str]| {
        let r = Command::new(env!("CARGO_BIN_EXE_vectorkai-cli"))
            .arg(&input)
            .arg(&output)
            .args(flags)
            .output()
            .unwrap();
        assert!(r.status.success(), "{}", String::from_utf8_lossy(&r.stderr));
        (
            String::from_utf8(r.stdout).unwrap(),
            fs::read(&output).unwrap(),
        )
    };
    let (report, automatic) = run(&["--preset", "auto"]);
    assert!(report
        .contains("Auto | logo | mosaic | spline | 1 | 16 | 0.045 | 3 | 0.65 | 1 | 3 | 3 | 128"));
    assert!(!report.contains("Fondo eliminado"));
    let (report, custom) = run(&[
        "--epsilon",
        "1.05",
        "--preset",
        "auto",
        "--precision",
        "2",
        "--speckle",
        "6",
        "--remove-background",
    ]);
    assert!(report.contains("Fondo eliminado"));
    assert_ne!(automatic, custom);
    let (_, manual) = run(&["--preset", "logo", "--remove-background"]);
    assert_eq!(manual, custom);
    fs::remove_file(output).unwrap();
    fs::remove_file(input).unwrap();
    fs::remove_dir(path).unwrap();
}

#[test]
fn preferences_are_optional_local_and_conservative() {
    let path = std::env::temp_dir().join(format!("VectorKai memoria {}", std::process::id()));
    fs::create_dir(&path).unwrap();
    let input = path.join("marca privada.png");
    let output = path.join("result.svg");
    let db = path.join("mis ajustes.txt");
    let mut mark = RgbImage::from_fn(128, 128, |x, y| {
        if (24..104).contains(&x) && (24..104).contains(&y) {
            Rgb([80, 40, 165])
        } else {
            Rgb([255, 255, 255])
        }
    });
    mark.save(&input).unwrap();
    let run = |options: &[&str]| {
        let r = Command::new(env!("CARGO_BIN_EXE_vectorkai-cli"))
            .arg(&input)
            .arg(&output)
            .arg("--preferences")
            .arg(&db)
            .args(options)
            .output()
            .unwrap();
        assert!(r.status.success(), "{}", String::from_utf8_lossy(&r.stderr));
        (
            String::from_utf8(r.stdout).unwrap(),
            fs::read(&output).unwrap(),
        )
    };
    let row = |text: String| {
        text.lines()
            .find_map(|s| s.strip_prefix("VK_SAMPLE "))
            .unwrap()
            .to_owned()
    };
    let (report, manual) = run(&["--preset", "logo", "--epsilon", "1.25", "--smooth", "2"]);
    let sample = row(report);
    assert!(!db.exists() && !sample.contains("marca"));
    let auto = ["--preset", "auto"];
    let (_, factory) = run(&auto);
    assert_ne!(factory, manual);
    fs::write(&db, format!("basura\n{sample}\n")).unwrap();
    let (text, learned) = run(&auto);
    assert!(text.contains("VK_MEMORY exact"));
    assert_eq!(learned, manual);
    assert_eq!(
        run(&[
            "--preset",
            "auto",
            "--epsilon",
            "0.65",
            "--smooth",
            "1",
            "--precision",
            "3"
        ])
        .1,
        factory
    );
    let binary = row(run(&["--preset", "binary"]).0);
    mark.put_pixel(24, 24, Rgb([255; 3]));
    mark.save(&input).unwrap();
    assert!(run(&auto).0.contains("VK_MEMORY similar"));
    fs::write(&db, binary).unwrap();
    assert!(!run(&auto).0.contains("VK_MEMORY"));
    fs::write(&db, &sample).unwrap();
    RgbImage::from_fn(128, 128, |x, y| Rgb([x as u8, y as u8, 24]))
        .save(&input)
        .unwrap();
    assert!(!run(&auto).0.contains("VK_MEMORY"));
    fs::write(&db, sample.replace("1.25", "NaN")).unwrap();
    mark.save(&input).unwrap();
    assert!(!run(&auto).0.contains("VK_MEMORY"));
    for file in [input, output, db] {
        fs::remove_file(file).unwrap();
    }
    fs::remove_dir(path).unwrap();
}

#[test]
fn editable_design_keeps_paint_shapes_and_letter_counters_separate() {
    let input = std::path::Path::new(env!("CARGO_MANIFEST_DIR")).join("../../pruebas/Diseno.png");
    let output = std::env::temp_dir().join(format!("VectorKai diseño {}.svg", std::process::id()));
    for remove in [false, true] {
        let mut cmd = Command::new(env!("CARGO_BIN_EXE_vectorkai-cli"));
        cmd.arg(&input)
            .arg(&output)
            .args(["--preset", "auto", "--editable"]);
        if remove {
            cmd.arg("--remove-background");
        }
        let result = cmd.output().unwrap();
        assert!(
            result.status.success(),
            "{}",
            String::from_utf8_lossy(&result.stderr)
        );
        assert!(String::from_utf8_lossy(&result.stdout).contains("Editable | 6"));
        let svg = fs::read_to_string(&output).unwrap();
        assert_eq!(svg.matches("<g id=").count(), if remove { 18 } else { 19 });
        assert_eq!(svg.contains("Fondo-"), !remove);
        assert_eq!(svg.matches("<linearGradient ").count(), 2);
        assert_eq!(svg.matches("<radialGradient ").count(), 4);
        assert_eq!(svg.matches("stop-opacity=\"0.0000\"").count(), 3);
        assert_eq!(svg.matches("id=\"Sombra-").count(), 3);
        assert_eq!(svg.matches("<ellipse ").count(), 3);
        assert!(svg.contains("<circle ") && svg.contains("Cuadrado-Degradado-"));
        let hex = svg
            .split("<polygon points=\"")
            .nth(1)
            .unwrap()
            .split('"')
            .next()
            .unwrap();
        assert_eq!(hex.split_whitespace().count(), 6);
        assert!(svg
            .lines()
            .any(|line| line.contains("fill-rule=\"evenodd\"") && line.matches('M').count() >= 3));
        assert!(!svg.contains("<image") && !svg.contains("<filter"));
    }
    fs::remove_file(output).unwrap();
}
