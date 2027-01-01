"""Holds a finished app bundle against what Google Play asks for (docs/store/store-build.md).
usage: check_bundle.py <file.aab> <bundletool.jar> <java> <folder for the apps made from it>
Fails when Google would refuse it, or when something of a test build is left in it."""
import json, os, re, struct, subprocess, sys, zipfile
aab, jar, java, out = sys.argv[1:5]
wrong = []
def tool(*a):
    r = subprocess.run([java, "-jar", jar, *a], capture_output=True, text=True)
    if r.returncode: sys.exit(f"bundletool {a[0]}: {r.stdout[-1500:]}{r.stderr[-3000:]}")
    return r.stdout
def say(name, value, ok=True):
    print(f"[Friendvale] Store check, {name}: {value}{'' if ok else '  <-- WRONG'}", flush=True)
    if not ok: wrong.append(name)

tool("validate", f"--bundle={aab}")
man = tool("dump", "manifest", f"--bundle={aab}")
def one(what):
    m = re.search(rf'{what}="([^"]*)"', man)
    return m.group(1) if m else ""
say("package", one("package"), one("package") == "cc.softora.friendvale")
say("version", f'{one("android:versionName")} ({one("android:versionCode")})', int(one("android:versionCode") or 0) > 1000)
say("made for Android API", one("android:targetSdkVersion"), int(one("android:targetSdkVersion") or 0) >= 36)
say("oldest Android API", one("android:minSdkVersion"), one("android:minSdkVersion") == "26")
say("test build", one("android:debuggable") or "no", one("android:debuggable") != "true")
rights = sorted(set(re.findall(r'<uses-permission[^>]*android:name="([^"]+)"', man)))
# ACCESS_NETWORK_STATE: Unity adds it for Application.internetReachability, by which online play notices a change from Wi-Fi to mobile data.
# Android gives it without asking the player. Look at every other new one before it goes in here.
known = {"android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE", "cc.softora.friendvale.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION"}
say("permissions", ", ".join(r.split(".")[-1] for r in rights), set(rights) <= known)

def pages(data):
    """The smallest memory page the parts of a native library line up with; Google asks for 16 KB (16384)."""
    if data[:5] != b"\x7fELF\x02": return 0
    at, = struct.unpack_from("<Q", data, 32); size, n = struct.unpack_from("<HH", data, 54)
    return min(struct.unpack_from("<Q", data, at + i * size + 48)[0] for i in range(n) if struct.unpack_from("<I", data, at + i * size)[0] == 1)
with zipfile.ZipFile(aab) as z:
    libs = [n for n in z.namelist() if n.endswith(".so") and "/lib/" in n]
    kinds = sorted({n.split("/lib/")[1].split("/")[0] for n in libs})
    say("chips", ", ".join(kinds), kinds == ["arm64-v8a"])
    for n in libs:
        p = pages(z.read(n)); say("16 KB pages, " + os.path.basename(n), p, p >= 16384)

os.makedirs(out, exist_ok=True)
key = os.path.join(out, "throwaway.p12")    # only so that the apps made here can be measured and installed
subprocess.run([os.path.join(os.path.dirname(java), "keytool"), "-genkeypair", "-keystore", key, "-storetype", "PKCS12", "-storepass", "throwaway",
    "-alias", "t", "-keyalg", "RSA", "-keysize", "2048", "-validity", "2", "-dname", "CN=throwaway"], check=True, capture_output=True)
sign = [f"--ks={key}", "--ks-pass=pass:throwaway", "--ks-key-alias=t"]
apks = os.path.join(out, "all.apks")
tool("build-apks", f"--bundle={aab}", f"--output={apks}", "--overwrite", *sign)
size = tool("get-size", "total", f"--apks={apks}").strip().splitlines()
low, high = (int(x) / 1e6 for x in size[-1].split(",")[-2:])
say("download for a player", f"{low:.1f} to {high:.1f} MB (our own limit 150, Google warns players above 200)", high < 200)
if high > 150: print("::warning::The download is over the project's own limit of 150 MB")
# What fills it: the game's own code, Unity's, and the rest, as packed in the file. Says at once what grew when the number does.
with zipfile.ZipFile(aab) as z:
    parts = {}
    for i in z.infolist():
        name = os.path.basename(i.filename) if i.filename.endswith((".so", ".dex")) else "symbols and lists, not downloaded" if i.filename.startswith(("BUNDLE-METADATA", "META-INF")) else "pictures, shapes, sounds and the rest"
        parts[name] = parts.get(name, 0) + i.compress_size
    say("what fills it, in MB", ", ".join(f"{n} {v / 1e6:.1f}" for n, v in sorted(parts.items(), key=lambda p: -p[1]) if v > 5e4))
# The same file as one app, for the pretend phone (phone-check.yml).
whole = os.path.join(out, "whole.apks")
tool("build-apks", f"--bundle={aab}", f"--output={whole}", "--overwrite", "--mode=universal", *sign)
with zipfile.ZipFile(whole) as z, open(os.path.join(out, "pretend-phone.apk"), "wb") as f: f.write(z.read("universal.apk"))
os.remove(key)
say("result", "good" if not wrong else "NOT GOOD: " + ", ".join(wrong))
sys.exit(1 if wrong else 0)
