"""Puts a signed app bundle on one of Google Play's test tracks (docs/store/store-build.md).
usage: publish.py <play-key.json> status
       publish.py <play-key.json> <file.aab> [--track internal] [--draft] [--notes "What's new"]
The key is a Google service account's file. It stays outside this repository, which is public. Needs only Python and openssl."""
import argparse, base64, json, os, subprocess, sys, tempfile, time, urllib.error, urllib.parse, urllib.request
APP = "cc.softora.friendvale"
API = "https://androidpublisher.googleapis.com/androidpublisher/v3/applications/" + APP
UPLOAD = "https://androidpublisher.googleapis.com/upload/androidpublisher/v3/applications/" + APP

class Refused(Exception): pass

def call(url, data=None, headers=None, method=None, wait=120):
    """Sends one request; gives back the answer's headers and its JSON."""
    try:
        with urllib.request.urlopen(urllib.request.Request(url, data=data, headers=headers or {}, method=method), timeout=wait) as r:
            text = r.read()
            return r.headers, json.loads(text) if text.strip() else {}
    except urllib.error.HTTPError as e:
        raise Refused(f"Google said {e.code}: {e.read().decode(errors='replace')[:1500]}") from None

def sign_in(path):
    with open(path) as f: key = json.load(f)
    b64 = lambda b: base64.urlsafe_b64encode(b).rstrip(b"=")
    now = int(time.time())
    claim = {"iss": key["client_email"], "scope": "https://www.googleapis.com/auth/androidpublisher", "aud": key["token_uri"], "iat": now, "exp": now + 3600}
    text = b64(b'{"alg":"RS256","typ":"JWT"}') + b"." + b64(json.dumps(claim).encode())
    with tempfile.NamedTemporaryFile("w") as f:    # only the owner can read it, and it goes when the block ends
        f.write(key["private_key"]); f.flush()
        sig = subprocess.run(["openssl", "dgst", "-sha256", "-sign", f.name], input=text, capture_output=True, check=True).stdout
    form = {"grant_type": "urn:ietf:params:oauth:grant-type:jwt-bearer", "assertion": (text + b"." + b64(sig)).decode()}
    return {"Authorization": "Bearer " + call(key["token_uri"], urllib.parse.urlencode(form).encode())[1]["access_token"]}

def send(me, edit, path):
    """Uploads the bundle and gives back its version number."""
    size = os.path.getsize(path)
    head, _ = call(f"{UPLOAD}/edits/{edit}/bundles?uploadType=resumable", b"", {**me, "X-Upload-Content-Type": "application/octet-stream", "X-Upload-Content-Length": str(size)}, "POST")
    print(f"sending {size / 1e6:.1f} MB", flush=True)
    with open(path, "rb") as f:
        return call(head["Location"], f, {**me, "Content-Type": "application/octet-stream", "Content-Length": str(size)}, "PUT", 1500)[1]["versionCode"]

def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("key"); p.add_argument("what", help="a signed .aab, or the word status")
    p.add_argument("--track", default="internal", choices=["internal", "alpha", "beta"])    # production is left to a person in Play Console
    p.add_argument("--draft", action="store_true", help="leave the release as a draft")
    p.add_argument("--notes", default="")
    a = p.parse_args()
    if a.what != "status" and "NOT-SIGNED" in a.what: sys.exit("This file isn't signed yet: tools/store/sign.sh")
    me = sign_in(a.key); me_json = {**me, "Content-Type": "application/json"}
    edit = call(f"{API}/edits", b"{}", me_json)[1]["id"]
    here = f"{API}/edits/{edit}"
    done = False
    try:
        if a.what != "status":
            code = send(me, edit, a.what)
            release = {"name": os.path.basename(a.what).removesuffix(".aab").removeprefix("friendvale-store-"), "versionCodes": [str(code)], "status": "draft" if a.draft else "completed"}
            if a.notes: release["releaseNotes"] = [{"language": call(f"{here}/details", headers=me)[1]["defaultLanguage"], "text": a.notes}]
            call(f"{here}/tracks/{a.track}", json.dumps({"track": a.track, "releases": [release]}).encode(), me_json, "PUT")
            call(f"{here}:commit", b"", me, "POST"); done = True
            print(f"version {code} is on the {a.track} track as {release['status']}")
        else:
            for t in call(f"{here}/tracks", headers=me)[1].get("tracks", []):
                for r in t.get("releases", []): print(t["track"], r.get("status"), r.get("name", "-"), ",".join(r.get("versionCodes", [])) or "no file")
    finally:
        if not done:    # an unfinished change is thrown away, so nothing half done stays at Google
            try: call(here, headers=me, method="DELETE")
            except Refused: pass

if __name__ == "__main__":
    try: main()
    except Refused as e: sys.exit(str(e))
