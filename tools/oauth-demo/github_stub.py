# Локальна заглушка OAuth-провайдера з тим самим API, що й GitHub (authorize / access_token / user / user/emails).
# Потрібна лише для демонстрації без інтернету; з справжнім GitHub ця заглушка не використовується.
# Перевіряє client_id, client_secret, одноразовий code і PKCE (S256) — як справжній провайдер.
import base64, hashlib, html, json, secrets, sys
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import urlparse, parse_qs, urlencode

CLIENT_ID = "demo-client-id"
CLIENT_SECRET = sys.argv[1] if len(sys.argv) > 1 else "demo-client-secret"
USER = {"id": 583231, "login": "octo-student", "name": "Octo Student"}
EMAILS = [{"email": "octo.student@example.com", "primary": True, "verified": True}]
CODES, TOKENS = {}, set()

def log(msg): sys.stderr.write(f"[github-stub] {msg}\n")

class H(BaseHTTPRequestHandler):
    def _json(self, status, body):
        data = json.dumps(body).encode()
        self.send_response(status); self.send_header("Content-Type", "application/json"); self.end_headers(); self.wfile.write(data)

    def do_GET(self):
        u = urlparse(self.path); q = {k: v[0] for k, v in parse_qs(u.query).items()}
        if u.path == "/login/oauth/authorize":
            log(f"authorize: client_id={q.get('client_id')} scope={q.get('scope')} code_challenge_method={q.get('code_challenge_method')}")
            if q.get("client_id") != CLIENT_ID:
                self.send_response(400); self.end_headers(); self.wfile.write(b"unknown client_id"); return
            code = secrets.token_urlsafe(16)
            CODES[code] = q
            ok = q["redirect_uri"] + "?" + urlencode({"code": code, "state": q["state"]})
            deny = q["redirect_uri"] + "?" + urlencode({"error": "access_denied", "state": q["state"]})
            page = f"""<!doctype html><meta charset=utf-8><title>Authorize LearnHub</title>
<body style="font-family:system-ui;max-width:420px;margin:60px auto;text-align:center">
<h2>Authorize <b>LearnHub</b></h2><p>LearnHub (demo) wants to access your account <b>{html.escape(USER['login'])}</b>:</p>
<ul style="text-align:left"><li>read:user — profile</li><li>user:email — email addresses (read-only)</li></ul>
<a id=authorize href="{html.escape(ok)}" style="display:inline-block;background:#2da44e;color:#fff;padding:10px 24px;border-radius:6px;text-decoration:none">Authorize</a>
&nbsp;<a id=cancel href="{html.escape(deny)}">Cancel</a>
<p style="color:#888;font-size:12px">Local OAuth stub (tools/oauth-demo)</p></body>"""
            self.send_response(200); self.send_header("Content-Type", "text/html; charset=utf-8"); self.end_headers(); self.wfile.write(page.encode()); return
        token = (self.headers.get("Authorization") or "").removeprefix("Bearer ").strip()
        if token not in TOKENS:
            return self._json(401, {"message": "Bad credentials"})
        if u.path == "/user": return self._json(200, {**USER, "email": None})
        if u.path == "/user/emails": return self._json(200, EMAILS)
        self._json(404, {"message": "Not Found"})

    def do_POST(self):
        if urlparse(self.path).path != "/login/oauth/access_token":
            return self._json(404, {"message": "Not Found"})
        form = {k: v[0] for k, v in parse_qs(self.rfile.read(int(self.headers["Content-Length"])).decode()).items()}
        issued = CODES.pop(form.get("code", ""), None)  # code одноразовий
        challenge = base64.urlsafe_b64encode(hashlib.sha256(form.get("code_verifier", "").encode()).digest()).rstrip(b"=").decode()
        checks = {
            "client_id": form.get("client_id") == CLIENT_ID,
            "client_secret": form.get("client_secret") == CLIENT_SECRET,
            "code": issued is not None,
            "pkce": issued is not None and challenge == issued.get("code_challenge"),
        }
        log("token exchange: " + ", ".join(f"{k}={'ok' if v else 'FAIL'}" for k, v in checks.items()))
        if not all(checks.values()):
            return self._json(400, {"error": "bad_verification_code"})
        token = "gho_" + secrets.token_hex(16); TOKENS.add(token)
        self._json(200, {"access_token": token, "token_type": "bearer", "scope": "read:user,user:email"})

    def log_message(self, *a): pass

log("listening on http://localhost:5098")
ThreadingHTTPServer(("127.0.0.1", 5098), H).serve_forever()
