"""Starts the finished test app on a connected (pretend) phone and looks at what a player would see.
usage: phone_check.py <app.apk> <folder for pictures> [file with the pretend phone's process number]   Fails when the player has no body, no buttons, or still is the plain test shape."""
import os, re, subprocess, sys, time
APP = "cc.softora.friendvale"
apk, out = sys.argv[1:3]
def gone(): return len(sys.argv) > 3 and not os.path.exists('/proc/' + open(sys.argv[3]).read().strip())
def adb(*a, wait=120, raw=False):
    try: r = subprocess.run(["adb", *a], capture_output=True, timeout=wait)
    except subprocess.TimeoutExpired: return b"" if raw else ""
    return r.stdout if raw else (r.stdout + r.stderr).decode(errors="replace")
def words(): return [l for l in adb("logcat", "-d", "-v", "time").splitlines() if "Unity" in l or "AndroidRuntime" in l or "DEBUG" in l]
def picture(name):
    p = adb("exec-out", "screencap", "-p", raw=True)
    if p[:4] == b"\x89PNG": open(f"{out}/phone-{name}.png", "wb").write(p); print("picture", name, len(p) // 1024, "KB", flush=True)
def said(what, seconds):
    end = time.time() + seconds
    while time.time() < end:
        for l in words():
            if what in l: return l
        if not adb("shell", "pidof", APP).strip(): print("the app is not running", flush=True)
        time.sleep(5)
end = time.time() + 420
while time.time() < end and adb("shell", "getprop", "sys.boot_completed").strip() != "1":
    if gone(): sys.exit("the pretend phone stopped by itself")
    time.sleep(4)
if time.time() >= end: sys.exit("the pretend phone never got ready")
print("booted", adb("shell", "getprop", "ro.product.cpu.abilist").strip(), flush=True)
time.sleep(15)
print(adb("install", "-r", "-g", apk, wait=400).strip()[-300:], flush=True)
adb("logcat", "-G", "8M"); adb("logcat", "-c"); adb("shell", "settings", "put", "system", "screen_off_timeout", "1800000"); adb("shell", "input", "keyevent", "82")
print(adb("shell", "monkey", "-p", APP, "-c", "android.intent.category.LAUNCHER", "1").strip()[-120:], flush=True)
def spots(l): return {k: (int(x), int(y)) for k, x, y in re.findall(r"([a-z]+) (\d+) (\d+)", l.split("Press", 1)[-1])} if l else {}
def press(at, k):
    if k in at: x, y = at[k]; adb("shell", "input", "swipe", str(x), str(y), str(x), str(y), "300")
def screen(name, seconds, since=0):
    """Waits until the app says that this screen is there (for the time after `since` such lines), and takes its picture."""
    end = time.time() + seconds
    while time.time() < end:
        got = [l for l in words() if f"[Friendvale] Screen {name} is there" in l]
        if len(got) > since: time.sleep(4); picture("screen-" + name.lower()); print(got[-1][-200:], flush=True); return spots(got[-1])
        time.sleep(3)
    print("NEVER CAME:", name, flush=True); picture("instead-of-" + name.lower()); missing.append(name); return {}
missing = []
# The way of a player: first picture, menu, settings, clothes, playing.
screen("Start", 240)
menu = screen("Menu", 480)
press(menu, "settings"); screen("Settings", 60); adb("shell", "input", "keyevent", "4"); screen("Menu", 60, 1)
press(menu, "clothes"); screen("Clothes", 240); adb("shell", "input", "keyevent", "4"); screen("Menu", 240, 2)
press(menu, "play"); play = screen("Play", 240)
line = said("[Friendvale] App ", 100); picture("early")
line = line or said("[Friendvale] App ", int(os.environ.get("WAIT", "400"))); picture("start")
ok = bool(line) and all(k in line for k in ("body True", "dressed True", "test buttons True", "jump button True", "test shape False", "problem none"))
if line:
    at = {k: (int(x), int(y)) for k, x, y in re.findall(r"(clothes|people|jump|crouch|screen) (\d+) (\d+)", line)}
    if "people" in at:
        def tap(k, hold=250): x, y = at[k]; adb("shell", "input", "swipe", str(x), str(y), str(x), str(y), str(hold))
        for _ in range(2): tap("people"); time.sleep(4)
        print("people button:", said("[Friendvale] People: ", 20)); time.sleep(75); picture("people")
        tap("clothes", 300); print("clothes button:", said("[Friendvale] Clothes: ", 20)); time.sleep(25); picture("clothes")
        tap("jump", 400); time.sleep(.5); picture("jump"); tap("crouch", 400); time.sleep(4); picture("crouch")
press(play, "map"); screen("Map", 60); adb("shell", "input", "keyevent", "4"); screen("Play", 60, 1)
press(play, "friends"); screen("Friends", 60)
ok = ok and not missing
log = words(); seen = set()
print("---- what the app said")
for l in log:
    t = re.sub(r"^\S+ \S+ ", "", l)
    if ("Friendvale]" in t or " E/" in l or l.split()[2:3] and l.split()[2].startswith(("E/", "F/")) or "Exception" in t or "Vulkan" in t or "Renderer" in t) and t not in seen: seen.add(t); print(t[:400])
print("RESULT:", "good" if ok else "NOT GOOD", "| screens missing:", missing or "none", "|", line)
sys.exit(0 if ok else 1)
