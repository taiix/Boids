"""Local server for the capsule editor. Serves this folder and saves what the page sends:

    POST /api/layout/<format>   JSON layout       -> layouts/<format>.json
    POST /api/export/<format>   PNG (exact size)  -> out/<store|library|master>/<file>.png   (checked: size, PNG)

    python server.py [port]      (default 8770, localhost only)
"""
import json
import os
import re
import sys
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer

HERE = os.path.dirname(os.path.abspath(__file__))
MANIFEST = os.path.join(HERE, "assets", "manifest.json")
FMT = re.compile(r"^[a-z_]+_\d+x\d+$")


class Handler(SimpleHTTPRequestHandler):
    def __init__(self, *a, **k):
        super().__init__(*a, directory=HERE, **k)

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def _reply(self, code, obj):
        body = json.dumps(obj).encode()
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_POST(self):
        parts = self.path.strip("/").split("/")
        if len(parts) != 3 or parts[0] != "api" or not FMT.match(parts[2]):
            return self._reply(404, {"error": "unknown endpoint"})
        kind, fmt = parts[1], parts[2]
        with open(MANIFEST) as f:
            info = json.load(f)["formats"].get(fmt)
        if info is None:
            return self._reply(404, {"error": "unknown format"})
        data = self.rfile.read(int(self.headers.get("Content-Length", 0)))
        if kind == "layout":
            json.loads(data)
            path = os.path.join(HERE, "layouts", fmt + ".json")
        elif kind == "export":
            if data[:8] != b"\x89PNG\r\n\x1a\n":
                return self._reply(400, {"error": "not a PNG"})
            w, h = int.from_bytes(data[16:20], "big"), int.from_bytes(data[20:24], "big")
            if (w, h) != (info["w"], info["h"]):
                return self._reply(400, {"error": f"size {w}x{h}, expected {info['w']}x{info['h']}"})
            path = os.path.join(HERE, "out", *info["output"].split("/")) + ".png"
            # Canvas PNGs are RGBA; Steam's capsules are opaque RGB.
            try:
                import io
                from PIL import Image
                buf = io.BytesIO()
                Image.open(io.BytesIO(data)).convert("RGB").save(buf, "PNG")
                data = buf.getvalue()
            except ImportError:
                pass
        else:
            return self._reply(404, {"error": "unknown endpoint"})
        os.makedirs(os.path.dirname(path), exist_ok=True)
        tmp = path + ".tmp"
        with open(tmp, "wb") as f:
            f.write(data)
        os.replace(tmp, path)
        self._reply(200, {"saved": os.path.relpath(path, HERE).replace("\\", "/")})

    def log_message(self, fmt, *args):
        if "POST" in (args[0] if args else ""):
            super().log_message(fmt, *args)


if __name__ == "__main__":
    port = int(sys.argv[1]) if len(sys.argv) > 1 else 8770
    print(f"Capsule editor: http://127.0.0.1:{port}/")
    ThreadingHTTPServer(("127.0.0.1", port), Handler).serve_forever()
