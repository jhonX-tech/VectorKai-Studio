use std::env;
use std::path::PathBuf;
use std::process::Command;

fn main() {
    if env::var("CARGO_CFG_TARGET_OS").as_deref() != Ok("windows") {
        return;
    }

    let manifest_dir = PathBuf::from(env::var("CARGO_MANIFEST_DIR").unwrap());
    let rc_file = manifest_dir.join("vectorkai.rc");
    let ico_file = manifest_dir.join("../../assets/vectorkai.ico");
    println!("cargo:rerun-if-changed={}", rc_file.display());
    println!("cargo:rerun-if-changed={}", ico_file.display());

    let out_dir = PathBuf::from(env::var("OUT_DIR").unwrap());
    let res_file = out_dir.join("vectorkai.res");

    let rc_exe = r"C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\rc.exe";
    if !std::path::Path::new(rc_exe).exists() {
        println!(
            "cargo:warning=rc.exe no encontrado en {}; se compila sin icono incrustado",
            rc_exe
        );
        return;
    }
    let status = match Command::new(rc_exe)
        .args(["/nologo", "/fo"])
        .arg(&res_file)
        .arg(&rc_file)
        .status()
    {
        Ok(s) => s,
        Err(e) => {
            println!("cargo:warning=No se pudo ejecutar rc.exe: {}", e);
            return;
        }
    };

    if !status.success() {
        println!("cargo:warning=rc.exe falló con código {:?}", status.code());
        return;
    }

    println!("cargo:rustc-link-arg-bins={}", res_file.display());
}
