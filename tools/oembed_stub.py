# Локальна заглушка oEmbed API (імітує YouTube) для демонстрації тайм-аутів, збоїв і кешу.
import json, time, sys
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import urlparse, parse_qs
HITS = {"n": 0}
class H(BaseHTTPRequestHandler):
    def do_GET(self):
        HITS["n"] += 1
        q = parse_qs(urlparse(self.path).query); url = q.get("url", [""])[0]
        sys.stderr.write(f"[stub] hit #{HITS['n']} url={url}\n")
        if "slow" in url: time.sleep(10)
        if "broken" in url:
            self.send_response(500); self.end_headers(); return
        if "missing" in url:
            self.send_response(404); self.end_headers(); return
        body = json.dumps({"title": "C# Tutorial - Full Course for Beginners", "author_name": "freeCodeCamp.org",
                           "thumbnail_url": "https://i.ytimg.com/vi/GhQdlIFylQ8/hqdefault.jpg", "type": "video"}).encode()
        self.send_response(200); self.send_header("Content-Type", "application/json"); self.end_headers(); self.wfile.write(body)
    def log_message(self, *a): pass
ThreadingHTTPServer(("127.0.0.1", 5099), H).serve_forever()
