#!/usr/bin/env python3
"""Makes every sound in Assets/_Friendvale/Art/Sound/Resources/Sound (see docs/sound.md).

  python3 tools/sound/make.py SOURCES [SAMPLE.wav]

SOURCES is a folder with clones of the two places the recordings come from (Art/Sound/LICENCES.md):
  gd/                       github.com/godotengine/godot-demo-projects
  Starter-Kit-Racing/, Starter-Kit-FPS/     github.com/KenneyNL
Needs numpy, scipy and ffmpeg. The same input always gives the same sounds.
"""
import subprocess, sys, os, wave
import numpy as np
from scipy import signal

SR = 48000
src = sys.argv[1]
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../..')
out = os.path.join(root, 'Assets/_Friendvale/Art/Sound/Resources/Sound')
os.makedirs(out, exist_ok=True)
rng = np.random.default_rng(7)
made = {}

def load(name, sr=SR):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', os.path.join(src, name), '-ac', '1', '-ar', str(sr), '-f', 'f32le', '-'], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).astype(float)

def save(name, x, peak, sr=SR):
    x = np.asarray(x, float)
    x = x * (peak / np.abs(x).max())
    made[name] = signal.resample_poly(x, SR, sr) if sr != SR else x
    data = (x * 32767 + rng.uniform(-0.5, 0.5, len(x))).round().clip(-32768, 32767).astype('<i2')
    with wave.open(os.path.join(out, name + '.wav'), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr); w.writeframes(data.tobytes())

def band(x, lo=None, hi=None, order=2, sr=SR):
    if lo: x = signal.sosfilt(signal.butter(order, lo, 'high', fs=sr, output='sos'), x)
    if hi: x = signal.sosfilt(signal.butter(order, hi, 'low', fs=sr, output='sos'), x)
    return x

def ring(n, modes):
    """Struck body: (Hz, seconds to fade, loudness) each."""
    t = np.arange(n) / SR
    y = np.zeros(n)
    for f, d, a in modes:
        y += a * np.sin(2 * np.pi * f * t + rng.uniform(0, 0.6)) * np.exp(-t / d) * (1 - np.exp(-t / 0.0006))
    return y

def put(y, x, at):
    i = int(at * SR); n = min(len(x), len(y) - i)
    if n > 0: y[i:i + n] += x[:n]

def edges(x, a=0.001, b=0.03):
    i, j = int(a * SR), int(b * SR)
    x = x.copy(); x[:i] *= np.linspace(0, 1, i); x[-j:] *= np.linspace(1, 0, j) ** 2
    return x

def grains(n, count, shape, lo, hi, short, long_):
    """Many tiny scrapes, as grit or blades of grass make; shape gives how likely one is at each moment, 0 to 1."""
    y = np.zeros(n)
    p = shape / shape.sum()
    for i in rng.choice(n, count, p=p):
        m = int(rng.uniform(short, long_) * SR)
        f = np.exp(rng.uniform(np.log(lo), np.log(hi)))
        g = signal.sosfilt(signal.butter(1, [f * 0.7, min(f * 1.4, SR * 0.45)], 'band', fs=SR, output='sos'), rng.normal(size=m))
        g *= np.exp(-np.arange(m) / (m * 0.3)) * rng.lognormal(0, 0.7) * shape[i] ** 0.5
        put(y, g, i / SR)
    return y

# ------------------------------------------------------------------ steps

# Real shoes, heard through the floor: the low part of Kenney's walking recording, cut into its steps.
shoes = load('Starter-Kit-FPS/sounds/walking.ogg')
e = signal.sosfiltfilt(signal.butter(2, 25, fs=SR, output='sos'), np.abs(shoes))
peaks, _ = signal.find_peaks(e, height=e.max() * 0.35, distance=int(0.28 * SR))
soles = []
for p in peaks:
    a = p
    while a > 0 and e[a] > e[p] * 0.08 and p - a < 0.05 * SR: a -= 1
    s = shoes[a:a + int(0.2 * SR)]
    if len(s) == int(0.2 * SR): soles.append(edges(s / np.abs(s).max(), 0.002, 0.08))

def bump(n, at, up, down):
    t = np.arange(n) / SR - at
    return np.where(t < 0, np.exp(t / up), np.exp(-np.maximum(t, 0) / down))

def step(ground, run, k):
    n = int(0.36 * SR); y = np.zeros(n)
    toe = rng.uniform(0.035, 0.05) if run else rng.uniform(0.085, 0.115)   # heel, then the ball of the foot
    sole = soles[k % len(soles)]
    if ground == 'road':
        put(y, band(sole, 60, 900) * 0.55, 0.004)
        heel = band(rng.normal(size=int(0.03 * SR)), 900, 5200, 1) * np.exp(-np.arange(int(0.03 * SR)) / (SR * 0.0035))
        put(y, heel * (0.16 if not run else 0.2), 0.004)
        put(y, ring(int(0.08 * SR), [(rng.uniform(150, 185), 0.014, 0.5), (rng.uniform(380, 460), 0.008, 0.25), (rng.uniform(1100, 1400), 0.003, 0.12)]), 0.004)
        put(y, heel * 0.08, toe)
        put(y, band(sole, 80, 600) * 0.2, toe)
        shape = 0.5 * bump(n, 0.006, 0.002, 0.012) + bump(n, toe, 0.012, 0.03) + 0.35 * bump(n, toe + 0.07, 0.02, 0.025)
        y += grains(n, 160 if not run else 210, shape, 1500, 7500, 0.0008, 0.004) * 0.075
    elif ground == 'grass':
        put(y, band(sole, 45, 320) * 0.6, 0.012)
        put(y, band(sole, 45, 260) * 0.25, toe + 0.02)
        shape = bump(n, 0.03, 0.012, 0.035) + 0.8 * bump(n, toe + 0.05, 0.03, 0.05)
        y += grains(n, 420 if not run else 520, shape, 1100, 8500, 0.0015, 0.011) * 0.075
        y += band(rng.normal(size=n), 700, 4200, 1) * shape * 0.05
    else:
        base = rng.uniform(0.93, 1.07)
        plank = [(96, 0.045, 0.9), (171, 0.034, 0.7), (287, 0.022, 0.5), (446, 0.014, 0.35), (702, 0.009, 0.22), (1130, 0.005, 0.12)]
        plank = [(f * base * rng.uniform(0.98, 1.02), d, a * rng.uniform(0.7, 1.2)) for f, d, a in plank]
        m = int(0.25 * SR)
        put(y, ring(m, plank) * 0.35, 0.004)
        put(y, ring(m, [(f * 1.04, d * 0.8, a) for f, d, a in plank]) * 0.17, toe)
        put(y, band(sole, 70, 1400) * 0.4, 0.004)
        knock = band(rng.normal(size=int(0.02 * SR)), 500, 3200, 1) * np.exp(-np.arange(int(0.02 * SR)) / (SR * 0.003))
        put(y, knock * 0.12, 0.004); put(y, knock * 0.05, toe)
        shape = bump(n, toe, 0.02, 0.04)
        y += grains(n, 60, shape, 1500, 5000, 0.001, 0.003) * 0.03
    return edges(y, 0.001, 0.08)

for ground, loud in (('road', 0.55), ('grass', 0.5), ('wood', 0.6)):
    for run in (0, 1):
        for k in range(5 if not run else 4):
            save(f"step_{ground}_{'run' if run else 'walk'}_{k + 1}", step(ground, run, k + run * 5), loud * (1.35 if run else 1) * 0.95)

# ------------------------------------------------------------------ the car

def around(x, h):
    """A loop through an echo or a filter, without a seam."""
    return np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(h, len(x)), len(x))

def noise(n, lo, hi, tilt=0.0):
    """Noise that loops without a seam; tilt in dB an octave."""
    f = np.fft.rfftfreq(n, 1 / SR)
    g = np.zeros(len(f)); on = f > 0
    g[on] = 1 / np.sqrt(1 + (lo / f[on]) ** 6) / np.sqrt(1 + (f[on] / hi) ** 6) * (f[on] / 1000) ** (tilt / 6.02)
    return np.fft.irfft(g * np.exp(2j * np.pi * rng.uniform(size=len(f))) * n ** 0.5, n)

def slow(n, cycles, low):
    """A gentle rise and fall that loops, low to 1."""
    t = np.arange(n) / n * 2 * np.pi
    y = sum(np.sin(t * c + rng.uniform(0, 6.28)) / c ** 0.5 for c in cycles)
    y = (y - y.min()) / (y.max() - y.min())
    return low + (1 - low) * y

def engine(rpm, load):
    """Four cylinders: every firing pushes the exhaust, no two quite alike, through a pipe, a silencer and the bonnet."""
    turns = int(round(rpm / 60 * 1.6 / 2)) * 2
    per = 60 / rpm * SR / 2                       # samples between two firings
    n = int(round(turns * 2 * per)); fires = turns * 2
    y = np.zeros(n)
    each = np.array([1.0, 0.9, 1.06, 0.95])       # cylinders differ, always in the same way
    wide = 0.0017 * (1500 / rpm) ** 0.45
    for i in range(fires):
        t = ((np.arange(n) - i * n / fires - rng.normal(0, 0.0045 * per) + n / 2) % n - n / 2) / SR
        a = each[i % 4] * rng.normal(1, 0.05 if load else 0.09)
        push = np.where(t > 0, (np.maximum(t, 0) / wide) * np.exp(1 - np.maximum(t, 0) / wide), 0)
        y += a * push
        if load: y += a * 0.35 * np.where(t > 0, np.exp(-np.maximum(t, 0) / (wide * 0.25)), 0) * noise(n, 300, 3500) * 0.35
    y -= y.mean()
    h = np.zeros(int(0.12 * SR)); h[0] = 1
    for s, a in ((0.0061, -0.45), (0.0098, 0.33), (0.0143, -0.2), (0.0217, 0.12)): h[int(s * SR)] += a
    h += ring(len(h), [(84, 0.02, 0.012), (147, 0.016, 0.012), (236, 0.012, 0.009), (415, 0.008, 0.006), (690, 0.005, 0.004)])
    y = around(y, h)
    f = np.fft.rfftfreq(n, 1 / SR); top = 1000 if load else 480
    # Less of the deep hum that a small speaker can't play anyway, more of the growl above it.
    y = np.fft.irfft(np.fft.rfft(y) * (f / 100) ** 1.7 / (1 + (f / top) ** 2) * (f / np.sqrt(f * f + 60 ** 2)), n)
    y /= np.sqrt((y ** 2).mean())
    whirr = noise(n, 500, 2600, -4); whirr /= np.sqrt((whirr ** 2).mean())
    beat = 1 + 0.35 * np.cos(2 * np.pi * np.arange(n) / n * fires)
    y += whirr * beat * (0.16 if load else 0.11) * (rpm / 3000) ** 0.5
    return np.tanh(y * 0.8)

for rpm in (800, 1700, 3000, 4800):
    for pull in (0, 1):
        save(f"engine_{rpm}_{'pull' if pull else 'coast'}", engine(rpm, pull), 0.7)

n = int(3 * SR)
whine = sum(a * np.sin(2 * np.pi * np.round(f * 3) / 3 * np.arange(n) / SR + i) for i, (f, a) in enumerate(((190, 1), (380, .35), (1140, .22), (1147, .15), (2280, .07))))
save('engine_electric', whine + noise(n, 200, 1500) / 6, 0.5)

n = int(4 * SR)
roll = noise(n, 90, 900, -3); roll /= roll.std()
hiss = noise(n, 900, 3800, -2); hiss /= hiss.std()
save('tyres', (roll + 0.28 * hiss) * slow(n, (3, 5, 9, 17), 0.72), 0.6)

def loop(x, over):
    """Cuts a recording so its end runs into its start."""
    m = int(over); a = np.sqrt(np.linspace(0, 1, m))
    y = x[:len(x) - m].copy(); y[:m] = y[:m] * a + x[len(x) - m:] * a[::-1]
    return y

skid = band(load('Starter-Kit-Racing/audio/skid.ogg'), 250, 6000)
save('skid', loop(skid[int(.1 * SR):int(3.3 * SR)], .4 * SR), 0.6)

thump = load('Starter-Kit-Racing/audio/impact.ogg')
def latch(y, at, loud):
    m = int(0.06 * SR)
    put(y, ring(m, [(rng.uniform(900, 1000), 0.007, .5), (rng.uniform(1750, 1950), 0.005, .5), (rng.uniform(2900, 3200), 0.0035, .35), (rng.uniform(4300, 4700), 0.002, .2)]) * loud, at)
    put(y, band(rng.normal(size=m), 1200, 6000, 1) * np.exp(-np.arange(m) / (SR * 0.002)) * loud * 0.25, at)
y = np.zeros(int(0.5 * SR))
latch(y, 0.004, 0.55); latch(y, 0.052, 0.3)
put(y, ring(int(0.2 * SR), [(120, 0.03, .3), (210, 0.02, .2)]), 0.055)
put(y, band(rng.normal(size=int(.3 * SR)), 300, 1500, 1) * bump(int(.3 * SR), .1, .06, .07) * 0.03, 0.08)
save('door_open', edges(y, .001, .1), 0.4)
y = np.zeros(int(0.6 * SR))
put(y, edges(band(thump[:int(.35 * SR)], 48, 420), .001, .2) * 0.8, 0.004)
put(y, ring(int(0.3 * SR), [(74, 0.05, .55), (128, 0.034, .45), (207, 0.022, .3), (331, 0.014, .2)]), 0.004)
latch(y, 0.006, 0.28); latch(y, 0.024, 0.16)
put(y, band(rng.normal(size=int(.2 * SR)), 250, 1800, 1) * np.exp(-np.arange(int(.2 * SR)) / (SR * .018)) * .12, 0.004)
save('door_close', edges(y, .001, .2), 0.75)

n = SR
t = np.arange(n) / SR
h = 0
for f, a in ((415, 1.0), (505, 0.9)):             # the two horns of a car, a third apart
    for k in range(1, 24):
        if f * k > 9000: break
        bell = 1 / (1 + (k / 4.5) ** 1.6) * (1 + 1.6 * np.exp(-((f * k - 2300) / 700) ** 2))
        h = h + a * bell * np.sin(2 * np.pi * f * k * t + k * k * 0.35 + rng.uniform(0, .5))
h = np.tanh(h / np.abs(h).max() * 1.6) + 0.02 * noise(n, 800, 5000)
echo = np.zeros(int(.09 * SR)); echo[0] = 1
for s, a in ((.007, .18), (.019, .14), (.034, .1), (.061, .07)): echo[int(s * SR)] = a
save('horn', around(h, echo), 0.7)

# ------------------------------------------------------------------ the place

A = 32000   # enough for what is far away, and small
town = 'gd/3d/truck_town/town/sound/'

def clean(x, floor, cut):
    """Takes the recorder's hiss down, never quite away, and leaves the calls."""
    f, t, Z = signal.stft(x, A, nperseg=1024)
    mag = np.abs(Z); hiss = np.percentile(mag, 30, axis=1, keepdims=True)
    gain = np.clip((mag / (hiss * cut)) ** 2, floor, 1)
    gain = signal.convolve2d(gain, np.ones((3, 5)) / 15, mode='same', boundary='symm')
    return signal.istft(Z * gain, A, nperseg=1024)[1][:len(x)]

dawn = load(town + 'mood_sunrise.ogg', A)
# Something beeps far off in the recording, always at the same height: below the birds, and its overtone among them.
f, P = signal.welch(dawn, A, nperseg=16384)
on = (f > 900) & (f < 1400); beep = f[on][np.argmax(P[on])]
calls = band(dawn, 1700, 11000, 6, A)
for k in (2, 3): calls = signal.sosfilt(signal.iirfilter(2, [beep * k - 45, beep * k + 45], btype='bandstop', fs=A, output='sos'), calls)
save('birds', loop(clean(calls, 0.22, 2.2), 1.5 * A), 0.6, A)
hum = band(band(dawn, 45, 420, 3, A), 45, 420, 1, A)
hum = np.tanh(hum / (3.2 * hum.std()))            # a knock near the microphone must not stand out
save('town_hum', loop(hum, 2 * A), 0.5, A)
save('dusk', loop(clean(band(load(town + 'mood_sunset.ogg', A), 300, 11000, 3, A), 0.3, 1.8), 1.5 * A), 0.6, A)
save('crickets', loop(band(load(town + 'mood_night.ogg', A), 900, 11000, 3, A), 1.2 * A), 0.45, A)

n = int(19 * SR)
gust = slow(n, (1, 2, 3, 5, 7), 0.25)
low, mid = noise(n, 60, 260, -4), noise(n, 220, 900, -5)
wind = low / low.std() * gust + 0.55 * mid / mid.std() * gust ** 2
save('wind', signal.resample(wind, n * 2 // 3), 0.5, A)
n = int(13 * SR)
gust = slow(n, (1, 2, 3, 4, 7, 11), 0.12)
rustle = noise(n, 1300, 5200, -2); rustle /= rustle.std()
flutter = np.abs(noise(n, 4, 26)); flutter = 0.45 + 0.55 * flutter / flutter.std() / 1.3
leaves = rustle * gust ** 1.3 * flutter
for i in range(2600):                             # single leaves that touch
    m = int(rng.uniform(.002, .012) * SR); at = rng.integers(0, n)
    g = band(rng.normal(size=m), 1800, 7500, 1) * np.hanning(m) * rng.lognormal(-.2, .7) * gust[at] ** 1.5
    leaves[(at + np.arange(m)) % n] += g * 0.9
save('leaves', signal.resample(leaves, n * 2 // 3), 0.5, A)

# ------------------------------------------------------------------ buttons

for i, f in enumerate((430, 470)):
    m = int(0.09 * SR)
    y = ring(m, [(f, .012, .6), (f * 2.3, .006, .2), (f * 0.52, .016, .4)])
    y += band(rng.normal(size=m), 400, 2200, 1) * np.exp(-np.arange(m) / (SR * .0022)) * .25
    save(f'tap_{i + 1}', edges(y, .0008, .03), 0.35)

print(len(made), 'sounds,', round(sum(len(x) for x in made.values()) / SR, 1), 'seconds,', len(soles), 'real steps found')

# ------------------------------------------------------------------ one file to listen to

if len(sys.argv) > 2:
    parts = []; words = []
    now = 0.0
    def add(what, x, gap=0.7):
        global now
        words.append((now, what)); parts.append(x); parts.append(np.zeros(int(gap * SR))); now += len(x) / SR + gap
    def hold(name, s, loud=1.0, fade=0.4):
        x = np.tile(made[name], int(s * SR / len(made[name])) + 1)[:int(s * SR)] * loud
        f = int(fade * SR); x[:f] *= np.linspace(0, 1, f); x[-f:] *= np.linspace(1, 0, f); return x
    def steps(ground, run):
        gap = .36 if run else .56; c = 7
        y = np.zeros(int((c * gap + .4) * SR))
        for i in range(c): put(y, made[f"step_{ground}_{'run' if run else 'walk'}_{i % (4 if run else 5) + 1}"] * (1 if run else .7), .05 + i * gap)
        return y
    for g in ('road', 'grass', 'wood'):
        for r in (0, 1): add(f"{'Running' if r else 'Walking'} on {g}", steps(g, r), .4)
    add('Car door opens, shuts', np.concatenate([made['door_open'], np.zeros(SR // 2), made['door_close']]))
    # A drive: the four engine loops mixed the way the game does it.
    T = 15; m = T * SR; t = np.arange(m) / SR
    gas = np.interp(t, [0, 1.5, 1.6, 8.8, 9, 15], [0, 0, 1, 1, 0, 0])
    speed = np.interp(t, [0, 1.5, 4, 6.4, 8.8, 13.5, 15], [0, 0, 8, 14, 20, 0, 0])
    tops = [8, 14, 24]; rpm = np.zeros(m)
    for i in range(0, m, 480):
        g = next(j for j in range(3) if speed[i] <= tops[j])
        rpm[i:i + 480] = max(800, 4600 * speed[i] / tops[g])
    rpm = signal.sosfiltfilt(signal.butter(1, 3, fs=SR, output='sos'), rpm)
    y = np.zeros(m); bases = [800, 1700, 3000, 4800]
    for i, b in enumerate(bases):
        w = np.interp(np.log(rpm), np.log(bases), np.eye(4)[i])
        for load_, l in (('pull', gas), ('coast', 1 - gas)):
            x = made[f'engine_{b}_{load_}']; at = np.cumsum(rpm / b) % len(x)
            y += np.interp(at, np.arange(len(x) + 1), np.append(x, x[0])) * np.sqrt(w * np.maximum(l, 0)) * (.62 if load_ == 'pull' else .4)
    y += hold('tyres', T) * np.clip(speed / 22, 0, 1) * .5
    add('Car: idles, drives off, changes gear, rolls out', y * .8)
    add('Horn', np.concatenate([hold('horn', .35, .7, .02), np.zeros(SR // 6), hold('horn', .8, .7, .02)]))
    add('Tyres slide', hold('skid', 1.5, .5, .15))
    add('Electric car', hold('engine_electric', 2.5, .3))
    add('Day: birds, light wind, the town far off', hold('birds', 12, .6) + hold('wind', 12, .22) + hold('town_hum', 12, .25))
    add('Under trees', hold('leaves', 9, .45) + hold('birds', 9, .35) + hold('wind', 9, .2))
    add('Evening', hold('dusk', 9, .6) + hold('wind', 9, .18))
    add('Night', hold('crickets', 9, .5) + hold('wind', 9, .15))
    add('Buttons', np.concatenate([np.concatenate([made[f'tap_{i % 2 + 1}'], np.zeros(SR // 3)]) for i in range(5)]))
    x = np.concatenate(parts).clip(-1, 1)
    with wave.open(sys.argv[2], 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32000).astype('<i2').tobytes())
    for a, what in words: print(f'{int(a // 60)}:{int(a % 60):02d} {what}')
