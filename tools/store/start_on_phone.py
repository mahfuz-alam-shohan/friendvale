"""Starts the store build's twin on a connected pretend phone and keeps pictures of the first picture, the menu and playing.
A store build says nothing about its screens, so this looks at the pictures: the menu is there when Play's yellow arrow is.
usage: start_on_phone.py <app.apk> <folder for pictures>"""
import io, subprocess, sys, time
from PIL import Image
APP = "cc.softora.friendvale"
apk, out = sys.argv[1:3]
def adb(*a, wait=120, raw=False):
    try: r = subprocess.run(["adb", *a], capture_output=True, timeout=wait)
    except subprocess.TimeoutExpired: return b"" if raw else ""
    return r.stdout if raw else (r.stdout + r.stderr).decode(errors="replace")
def look():
    p = adb("exec-out", "screencap", "-p", raw=True)
    try: return Image.open(io.BytesIO(p)).convert("RGB")
    except Exception: return None
def keep(im, name):
    if im: im.save(f"{out}/store-{name}.png"); print("picture", name, im.size, flush=True)
def alive(): return bool(adb("shell", "pidof", APP).strip())
def arrow(im):
    """Whether the menu's yellow arrow stands at the lower left."""
    w, h = im.size
    if w < h: return False
    part = im.crop((int(h * .1), int(h * .8), int(h * .35), int(h * .95)))
    return sum(1 for r, g, b in part.getdata() if r > 225 and 170 < g < 225 and b < 90) > part.width * part.height * .01
def quit_(why, code):
    log = adb("logcat", "-d", "-v", "brief")
    print("---- what the app said")
    seen = set()
    for l in log.splitlines():
        if ("Unity" in l or "AndroidRuntime" in l or "DEBUG" in l or l.startswith("F/")) and l not in seen and len(seen) < 150: seen.add(l); print(l[:300])
    print("---- memory"); print("\n".join(l for l in adb("shell", "dumpsys", "meminfo", APP).splitlines() if "TOTAL" in l or "Native" in l or "Graphics" in l))
    print("[Friendvale] Pretend phone:", why); sys.exit(code)

end = time.time() + 480
while time.time() < end and adb("shell", "getprop", "sys.boot_completed").strip() != "1": time.sleep(4)
if time.time() >= end: sys.exit("the pretend phone never got ready")
time.sleep(20)
print("phone", adb("shell", "getprop", "ro.product.cpu.abilist").strip(), "Android", adb("shell", "getprop", "ro.build.version.release").strip(), flush=True)
said = adb("install", "-r", "-g", apk, wait=600).strip(); print(said[-300:], flush=True)
if "Success" not in said: sys.exit("could not be installed")
adb("logcat", "-G", "8M"); adb("logcat", "-c")
adb("shell", "settings", "put", "system", "screen_off_timeout", "1800000"); adb("shell", "settings", "put", "secure", "immersive_mode_confirmations", "confirmed")
adb("shell", "input", "keyevent", "82"); adb("shell", "input", "keyevent", "3"); time.sleep(3)
began = time.time()
print(adb("shell", "monkey", "-p", APP, "-c", "android.intent.category.LAUNCHER", "1").strip()[-80:], flush=True)
time.sleep(12); first = False; menu = None; n = 0
while time.time() - began < 900:
    if not alive(): keep(look(), "stopped"); quit_("the app stopped by itself before the menu", 1)
    im = look()
    if im and im.width > im.height:
        if arrow(im): menu = im; break
        if not first and time.time() - began > 25: keep(im, "opening"); first = True
    n += 1; time.sleep(6)
if not menu: keep(look(), "no-menu"); quit_("the menu never came", 1)
print(f"menu after {time.time() - began:.0f} s (a PC draws this without a graphics chip, a phone is much faster)", flush=True)
time.sleep(12); keep(look(), "menu")
w, h = menu.size; x, y = str(int(h * .284)), str(int(h * .887))
adb("shell", "input", "swipe", x, y, x, y, "500")
began = time.time(); time.sleep(20)
while time.time() - began < 420:
    if not alive(): quit_("the app stopped by itself after Play", 1)
    im = look()
    if im and not arrow(im): break
    time.sleep(6)
else: keep(look(), "still-menu"); quit_("Play did not open the town", 1)
time.sleep(60); keep(look(), "playing")
adb("shell", "input", "keyevent", "3"); time.sleep(6); adb("shell", "monkey", "-p", APP, "-c", "android.intent.category.LAUNCHER", "1"); time.sleep(25)
if not alive(): quit_("the app stopped when it was put away and opened again", 1)
keep(look(), "back-again")
quit_("good: opened, menu, playing, put away and opened again", 0)
