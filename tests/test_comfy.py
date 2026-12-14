"""Pruebas del puente con respuestas simuladas, sin conectarse a ComfyUI."""
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "scripts"))
import vectorkai_ai as bridge


class ComfyBridgeTest(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.dest = Path(folder.name) / "preparado.png"
        self.image = ROOT / "pruebas" / "Ejemplo.png"
        self.urls = []
        self.models = []
        self.data = {}

    def simulate(self, request, **kwargs):
        url = request if isinstance(request, str) else request.full_url
        path = bridge.urllib.parse.urlparse(url).path
        self.urls.append(path)
        if path == "/system_stats":
            payload = {"system": {"comfyui_version": "prueba"}}
        elif path == "/object_info/UpscaleModelLoader":
            payload = {"UpscaleModelLoader": {"input": {"required": {"model_name": [self.models]}}}}
        elif path == "/upload/image":
            self.assertNotIn(self.image.name.encode(), request.data)
            self.assertNotIn(b"\r\n\r\ntrue", request.data)
            payload = {"name": "fuente.png"}
        elif path == "/prompt":
            self.data = json.loads(request.data)["prompt"]
            self.assertEqual(self.data["1"]["inputs"]["image"], "fuente.png")
            payload = {"prompt_id": "test"}
        elif path == "/history/test":
            payload = {"test": {"outputs": {"3": {"images": [{"filename": "test.png"}]}}}}
        elif path == "/view":
            return io.BytesIO(self.image.read_bytes())
        else:
            self.fail(path)
        return io.BytesIO(json.dumps(payload).encode())

    def process(self, name):
        workflow = ROOT / "workflows" / ("vectorkai_ai_" + name + ".json")
        args = ["bridge", str(self.image), "--workflow", str(workflow), "--prepare-png", str(self.dest)]
        with patch.object(sys, "argv", args), patch.object(bridge.urllib.request, "urlopen", self.simulate):
            return bridge.main()

    def test_lanczos_requires_no_model(self):
        self.assertEqual(self.process("preprocess"), 0)
        self.assertEqual(self.data["2"]["inputs"]["scale_by"], 2)
        self.assertEqual(self.dest.read_bytes(), self.image.read_bytes())
        self.assertNotIn("/object_info/UpscaleModelLoader", self.urls)

    def test_model_checked_before_upload(self):
        with self.assertRaisesRegex(ValueError,"UltraSharp"):
            self.process("upscale_model")
        self.assertNotIn("/upload/image", self.urls)
        self.assertFalse(self.dest.exists())
        self.models = ["4x-UltraSharp.pth"]
        self.assertEqual(self.process("upscale_model"), 0)
        self.assertTrue(self.dest.is_file())

    def test_offline_never_uploads(self):
        with patch.object(bridge,"check_comfyui",return_value=(False,"offline")):
            self.assertEqual(self.process("preprocess"),2)
        self.assertEqual(self.urls,[])
        self.assertFalse(self.dest.exists())


if __name__ == "__main__":
    unittest.main()
