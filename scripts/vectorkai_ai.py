#!/usr/bin/env python3
"""
VectorKai AI Mode — Puente ligero entre ComfyUI (API REST) y vectorkai-cli.exe.

Flujo:
  imagen original -> ComfyUI (limpieza / upscale / modelo IA) -> PNG mejorado -> vectorkai-cli.exe -> SVG con capas

Sin dependencias externas (solo librería estándar de Python 3).
"""

import argparse
import json
import mimetypes
import os
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.dirname(SCRIPT_DIR)
DEFAULT_EXE = os.path.join(PROJECT_DIR, "vectorkai-cli.exe")
if not os.path.isfile(DEFAULT_EXE):
    DEFAULT_EXE = os.path.join(PROJECT_DIR, "target", "release", "vectorkai-cli.exe")
DEFAULT_WORKFLOW = os.path.join(PROJECT_DIR, "workflows", "vectorkai_ai_preprocess.json")


def check_comfyui(base_url: str, timeout: float = 3.0) -> tuple[bool, str]:
    url = base_url.rstrip("/") + "/system_stats"
    try:
        with urllib.request.urlopen(url, timeout=timeout) as resp:
            data = json.loads(resp.read().decode("utf-8", errors="replace"))
            sys_info = data.get("system", {})
            ver = sys_info.get("comfyui_version", "desconocida")
            return True, f"ComfyUI online (v{ver}) en {base_url}"
    except Exception as e:
        return False, f"ComfyUI no responde en {base_url}: {e}"


def upload_image(base_url: str, image_path: str) -> str:
    boundary = "----VectorKai" + uuid.uuid4().hex
    ext = os.path.splitext(image_path)[1].lower()
    filename = "vectorkai_" + uuid.uuid4().hex + (ext if ext in {".png", ".jpg", ".jpeg", ".webp", ".bmp"} else ".png")
    ctype = mimetypes.guess_type(filename)[0] or "application/octet-stream"
    with open(image_path, "rb") as f:
        file_bytes = f.read()

    parts = [
        f"--{boundary}\r\n".encode("utf-8"),
        f'Content-Disposition: form-data; name="image"; filename="{filename}"\r\n'.encode("utf-8"),
        f"Content-Type: {ctype}\r\n\r\n".encode("utf-8"),
        file_bytes,
        f"\r\n--{boundary}\r\n".encode("utf-8"),
        b'Content-Disposition: form-data; name="overwrite"\r\n\r\nfalse',
        f"\r\n--{boundary}--\r\n".encode("utf-8"),
    ]
    body = b"".join(parts)

    req = urllib.request.Request(
        base_url.rstrip("/") + "/upload/image",
        data=body,
        headers={"Content-Type": f"multipart/form-data; boundary={boundary}"},
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=30) as resp:
        res = json.loads(resp.read().decode("utf-8"))
        sub = res.get("subfolder", "")
        name = res["name"]
        return f"{sub}/{name}" if sub else name


def inject_workflow_inputs(
    wf: dict,
    uploaded_name: str | None,
    model_override: str | None,
    prompt_text: str | None = None,
    negative_text: str | None = None,
) -> dict:
    if isinstance(wf.get("nodes"), list) and isinstance(wf.get("links"), list):
        raise ValueError(
            "El archivo JSON está en formato de interfaz (UI) de ComfyUI, no en formato API. "
            "Exportalo desde ComfyUI usando: Workflow -> Export (API)."
        )
    updated = json.loads(json.dumps(wf))
    replaced_image = False
    clip_nodes = []
    for node_id, node in updated.items():
        if not isinstance(node, dict):
            continue
        cls = node.get("class_type", "")
        inputs = node.get("inputs", {})
        meta_title = str((node.get("_meta") or {}).get("title", "")).lower()
        if uploaded_name:
            if cls == "LoadImage":
                inputs["image"] = uploaded_name
                replaced_image = True
            elif isinstance(inputs.get("image"), str) and inputs["image"] == "INPUT_IMAGE_PLACEHOLDER":
                inputs["image"] = uploaded_name
                replaced_image = True
        if model_override and cls == "UpscaleModelLoader" and "model_name" in inputs:
            inputs["model_name"] = model_override
        if cls == "CLIPTextEncode" and "text" in inputs:
            clip_nodes.append((meta_title, inputs))

    # Inyección opcional de prompts (positivo y negativo) para workflows txt2img/img2img.
    # Títulos esperados en _meta.title: VK_PROMPT / pos / prompt y VK_NEGATIVE / neg.
    if prompt_text or negative_text:
        if not clip_nodes:
            raise ValueError(
                "Se envió --prompt/--negative, pero el workflow no contiene ningún nodo CLIPTextEncode."
            )
        applied_pos = False
        applied_neg = False
        for title, inputs in clip_nodes:
            is_neg = ("vk_negative" in title) or ("neg" in title)
            is_pos = ("vk_prompt" in title) or ("pos" in title) or ("prompt" in title)
            if negative_text and is_neg:
                inputs["text"] = negative_text
                applied_neg = True
            elif prompt_text and (is_pos or not is_neg):
                inputs["text"] = prompt_text
                applied_pos = True
        if prompt_text and not applied_pos:
            raise ValueError(
                "No se encontró un nodo CLIPTextEncode positivo (título esperado: VK_PROMPT o sin 'neg')."
            )
        if negative_text and not applied_neg:
            raise ValueError(
                "No se encontró un nodo CLIPTextEncode negativo (título esperado: VK_NEGATIVE o 'neg')."
            )

    if uploaded_name and not replaced_image:
        raise ValueError("El workflow no tiene un nodo LoadImage ni 'INPUT_IMAGE_PLACEHOLDER'.")
    return updated


def check_upscaler(base_url: str, workflow: dict) -> None:
    """Verifica el modelo solicitado antes de enviar el archivo a ComfyUI."""
    requested = [node["inputs"]["model_name"] for node in workflow.values()
                 if isinstance(node, dict) and node.get("class_type") == "UpscaleModelLoader"]
    if not requested:
        return
    url = base_url.rstrip("/") + "/object_info/UpscaleModelLoader"
    with urllib.request.urlopen(url, timeout=10) as response:
        info = json.load(response)
    node = info.get("UpscaleModelLoader")
    if not node:
        raise ValueError("Falta el nodo de escalado. Prueba Ampliar 2× con Lanczos.")
    spec = node["input"]["required"]["model_name"]
    choices = []
    if isinstance(spec[0], list):
        choices = spec[0]
    elif len(spec)>1 and isinstance(spec[1], dict):
        choices = spec[1].get("options", [])
    for name in requested:
        if name not in choices:
            raise ValueError(f"ComfyUI no ofrece {name}. Prueba Ampliar 2× con Lanczos.")


def submit_prompt(base_url: str, workflow: dict) -> str:
    payload = json.dumps({"prompt": workflow, "client_id": "vectorkai-" + uuid.uuid4().hex[:8]}).encode("utf-8")
    req = urllib.request.Request(
        base_url.rstrip("/") + "/prompt",
        data=payload,
        headers={"Content-Type": "application/json"},
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=30) as resp:
        res = json.loads(resp.read().decode("utf-8"))
        if "error" in res:
            raise RuntimeError(f"ComfyUI rechazó el workflow: {res['error']}")
        return res["prompt_id"]


def wait_for_output_image(base_url: str, prompt_id: str, timeout_s: int = 180) -> dict:
    url = base_url.rstrip("/") + f"/history/{prompt_id}"
    deadline = time.time() + timeout_s
    while time.time() < deadline:
        with urllib.request.urlopen(url, timeout=15) as resp:
            hist = json.loads(resp.read().decode("utf-8"))
        if prompt_id in hist:
            entry = hist[prompt_id]
            status = entry.get("status", {})
            if status.get("status_str") == "error":
                raise RuntimeError(f"Error ejecutando workflow en ComfyUI: {status}")
            outputs = entry.get("outputs", {})
            for node_out in outputs.values():
                images = node_out.get("images") or []
                if images:
                    return images[0]
            raise RuntimeError("El workflow terminó sin generar ninguna imagen de salida.")
        time.sleep(0.6)
    raise TimeoutError(f"ComfyUI no terminó en {timeout_s} segundos.")


def is_valid_image_bytes(data: bytes) -> bool:
    if len(data) < 12:
        return False
    if data[:8] == b"\x89PNG\r\n\x1a\n":
        return True
    if data[:3] == b"\xff\xd8\xff":
        return True
    if data[:2] == b"BM":
        return True
    if data[:4] == b"RIFF" and data[8:12] == b"WEBP":
        return True
    return False


def download_image(base_url: str, img_meta: dict, dest_path: str) -> None:
    params = urllib.parse.urlencode({
        "filename": img_meta["filename"],
        "subfolder": img_meta.get("subfolder", ""),
        "type": img_meta.get("type", "output"),
    })
    url = base_url.rstrip("/") + f"/view?{params}"
    with urllib.request.urlopen(url, timeout=60) as resp:
        data = resp.read()
    if not is_valid_image_bytes(data):
        raise RuntimeError("La respuesta de ComfyUI no es una imagen válida (PNG/JPEG/BMP/WEBP).")
    with open(dest_path, "xb") as f:
        f.write(data)


def run_vectorkai(exe_path: str, src: str, dst: str, preset: str, layers: str, colors: int | None) -> int:
    cmd = [exe_path, src, dst, "--preset", preset, "--layers", layers]
    if colors is not None:
        cmd += ["--colors", str(colors)]
    proc = subprocess.run(cmd)
    return proc.returncode


def main() -> int:
    p = argparse.ArgumentParser(description="VectorKai Modo IA (ComfyUI + VectorKai)")
    p.add_argument("input", nargs="?", help="Imagen de entrada (PNG/JPG/BMP/WEBP)")
    p.add_argument("output", nargs="?", help="Ruta SVG de salida (opcional)")
    p.add_argument("--comfy-url", default="http://127.0.0.1:8188", help="URL de ComfyUI")
    p.add_argument("--prepare-png", help="Guardar solo el preproceso en una ruta PNG nueva")
    p.add_argument("--workflow", default=DEFAULT_WORKFLOW, help="Workflow API JSON de ComfyUI")
    p.add_argument("--model", default=None, help="Nombre del modelo upscale (para UpscaleModelLoader)")
    p.add_argument("--prompt", default=None, help="Prompt positivo (para workflows CLIPTextEncode)")
    p.add_argument("--prompt-file", default=None, help="Archivo UTF-8 con prompt positivo")
    p.add_argument("--negative", default=None, help="Prompt negativo (para workflows CLIPTextEncode)")
    p.add_argument("--negative-file", default=None, help="Archivo UTF-8 con prompt negativo")
    p.add_argument("--sketch", default=None, help="Imagen boceto opcional para Gen IA")
    p.add_argument("--preset", default="logo", choices=["auto", "logo", "poster", "photo", "pixel", "binary"])
    p.add_argument("--layers", default="color", choices=["color", "shape", "flat"])
    p.add_argument("--colors", type=int, default=None, help="Máximo de colores en paleta")
    p.add_argument("--timeout", type=int, default=180, help="Tiempo máximo esperando a ComfyUI (s)")
    p.add_argument("--exe", default=DEFAULT_EXE, help="Ruta a vectorkai-cli.exe")
    p.add_argument("--check", action="store_true", help="Solo comprobar si ComfyUI está activo")
    p.add_argument("--fallback", action="store_true", help="Si ComfyUI está apagado, vectorizar directo sin IA")
    args = p.parse_args()

    online, msg = check_comfyui(args.comfy_url)
    if args.check:
        print(msg)
        return 0 if online else 2

    if not args.input:
        p.print_help()
        return 1
    if not os.path.isfile(args.input):
        print(f"Error: no existe la imagen '{args.input}'", file=sys.stderr)
        return 1
    if args.prepare_png and (not args.prepare_png.lower().endswith(".png") or os.path.exists(args.prepare_png) or args.fallback):
        p.error("--prepare-png requiere un PNG nuevo y no admite --fallback")
    if not args.prepare_png and not os.path.isfile(args.exe):
        print(f"Error: no existe '{args.exe}'", file=sys.stderr)
        return 1

    output_path = args.output or (os.path.splitext(args.input)[0] + ".svg")

    if not online:
        print(f"[AVISO] {msg}")
        if args.fallback:
            print("[FALLBACK] Vectorizando directamente con VectorKai sin preproceso IA...")
            return run_vectorkai(args.exe, args.input, output_path, args.preset, args.layers, args.colors)
        print("Inicia ComfyUI y pulsa ↻ para volver a conectar.", file=sys.stderr)
        return 2

    print(f"[IA] {msg}")
    print(f"[IA] Workflow: {args.workflow}")
    with open(args.workflow, "r", encoding="utf-8") as f:
        wf = json.load(f)

    prompt_text = args.prompt
    if args.prompt_file:
        with open(args.prompt_file, "r", encoding="utf-8") as pf:
            prompt_text = pf.read().strip()
    negative_text = args.negative
    if args.negative_file:
        with open(args.negative_file, "r", encoding="utf-8") as nf:
            negative_text = nf.read().strip()

    source_img = args.sketch if (args.sketch and os.path.isfile(args.sketch)) else args.input
    checked = inject_workflow_inputs(wf, "vectorkai.png", args.model, prompt_text, negative_text)
    check_upscaler(args.comfy_url, checked)
    uploaded_name = upload_image(args.comfy_url, source_img)
    wf_ready = inject_workflow_inputs(wf, uploaded_name, args.model, prompt_text, negative_text)
    prompt_id = submit_prompt(args.comfy_url, wf_ready)
    print(f"[IA] Procesando en ComfyUI (prompt_id={prompt_id})...")
    img_meta = wait_for_output_image(args.comfy_url, prompt_id, timeout_s=args.timeout)

    if args.prepare_png:
        download_image(args.comfy_url, img_meta, args.prepare_png)
        return 0

    with tempfile.TemporaryDirectory(prefix="vectorkai_ai_") as tmpdir:
        cleaned_png = os.path.join(tmpdir, "reconstructed.png")
        download_image(args.comfy_url, img_meta, cleaned_png)
        print(f"[IA] Imagen reconstruida recibida -> vectorizando con VectorKai...")
        return run_vectorkai(args.exe, cleaned_png, output_path, args.preset, args.layers, args.colors)


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError, KeyError, RuntimeError) as exc:
        print(f"ComfyUI · {exc}", file=sys.stderr)
        raise SystemExit(1)
