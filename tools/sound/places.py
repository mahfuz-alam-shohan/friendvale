"""Sounds of garage, car wash and petrol station, of fire and of breaking glass, made from nothing. python3 tools/sound/places.py"""
import os
import wave

import numpy as np
from scipy.signal import butter, sosfilt, sosfiltfilt

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/_Friendvale/Art/Sound/Resources/Sound")
R = 32000
dice = np.random.default_rng(7)


def band(x, lo, hi, n=2):
    kind = "band" if lo and hi else "low" if hi else "high"
    return sosfilt(butter(n, [lo, hi] if lo and hi else hi or lo, kind, fs=R, output="sos"), x)


def loop(x, over=.6):
    """Joins the end to the start without a seam."""
    k = int(over * R)
    t = np.linspace(0, np.pi / 2, k)
    y = x[:-k].copy()
    y[:k] = y[:k] * np.sin(t) + x[-k:] * np.cos(t)
    return y


def save(name, x, loud):
    x = x - x.mean()
    x = np.tanh(x / np.abs(x).max() * 1.3) / np.tanh(1.3) * loud
    with wave.open(f"{OUT}/{name}.wav", "wb") as f:
        f.setnchannels(1); f.setsampwidth(2); f.setframerate(R)
        f.writeframes((x * 32767).astype("<i2").tobytes())
    print(name, round(len(x) / R, 2), "s, level", round(20 * np.log10(np.sqrt((x ** 2).mean())), 1), "dB")


def slow(n, hz, deep):
    """A wave of loudness that wanders."""
    w = np.interp(np.arange(n), np.arange(0, n + R, R / hz), dice.standard_normal(int(n / R * hz) + int(hz) + 1)[:len(np.arange(0, n + R, R / hz))])
    return 1 + deep * w / 2.5


def water(sec=7.):
    """A pressure washer on metal: a wide hiss, its splashing and single heavy drops."""
    n = int(sec * R)
    w = dice.standard_normal(n)
    x = band(w, 1800, 9000) * .55 * slow(n, 9, .25) + band(w, 350, 1500) * .75 * slow(n, 5, .3) + band(dice.standard_normal(n), 90, 260) * .5
    for at in dice.integers(0, n - 900, int(sec * 55)):
        f, k = dice.uniform(500, 1900), 700
        t = np.arange(k) / R
        x[at:at + k] += np.sin(2 * np.pi * (f + 900 * t / .02) * t) * np.exp(-t * 260) * dice.uniform(.1, .7)
    return loop(x)


def brush(sec=6.):
    """Soft bristles that turn past a car, and the motor that turns them."""
    n = int(sec * R)
    t = np.arange(n) / R
    turn = .5 + .5 * np.sin(2 * np.pi * 3.5 * t) ** 2
    x = band(dice.standard_normal(n), 250, 2600) * turn * .8 * slow(n, 3, .2)
    motor = sum(np.sin(2 * np.pi * 98 * k * t + k) / k ** 1.3 for k in range(1, 8)) * .22
    return loop(x + motor * (1 + .05 * np.sin(2 * np.pi * 7 * t)))


def motor(sec=4.):
    """An electric pump: the lift's oil, petrol through a meter."""
    n = int(sec * R)
    t = np.arange(n) / R
    x = sum(np.sin(2 * np.pi * 49.5 * k * t + k * k) * a for k, a in ((1, .5), (2, 1.), (3, .35), (4, .5), (6, .3), (8, .16), (12, .1)))
    whine = np.sin(2 * np.pi * 1180 * t + 1.4 * np.sin(2 * np.pi * 24.75 * t)) * .05
    return loop(x * .5 + whine + band(dice.standard_normal(n), 500, 3000) * .16)


def fire(sec=8.):
    n = int(sec * R)
    x = band(dice.standard_normal(n), 45, 240) * 1.6 * slow(n, 6, .5) + band(dice.standard_normal(n), 400, 3500) * .13 * slow(n, 9, .5)
    for at in dice.integers(0, n - 1500, int(sec * 16)):
        k = int(dice.integers(120, 900))
        x[at:at + k] += band(dice.standard_normal(k), 900, 7000) * np.exp(-np.arange(k) / k * 7) * dice.uniform(.3, 2.2)
    return loop(x)


def glass(sec=1.5):
    """A pane bursts and its crumbs patter down."""
    n = int(sec * R)
    t = np.arange(n) / R
    x = band(dice.standard_normal(n), 2500, 13000) * np.exp(-t * 26) * 1.5
    x += band(dice.standard_normal(n), 300, 1200) * np.exp(-t * 60) * .9
    for i in range(130):
        at = int(min(.95, dice.exponential(.24)) * R)
        f, k = dice.uniform(2800, 11000), int(dice.uniform(.02, .10) * R)
        k = min(k, n - at)
        q = np.arange(k) / R
        x[at:at + k] += np.sin(2 * np.pi * f * q + dice.uniform(0, 6)) * np.exp(-q * dice.uniform(60, 160)) * dice.uniform(.05, .4) * np.exp(-at / R * 1.6)
    return x * np.minimum(1, (sec - t) / .2)


def wrench(sec=.95):
    """An impact wrench on a wheel nut."""
    n = int(sec * R)
    t = np.arange(n) / R
    x = band(dice.standard_normal(n), 1500, 6000) * .20
    at, gap = 0., .034
    while at < sec - .12:
        i, k = int(at * R), 1100
        q = np.arange(min(k, n - i)) / R
        x[i:i + len(q)] += (np.sin(2 * np.pi * 1450 * q) * .5 + np.sin(2 * np.pi * 2630 * q) * .4 + np.sin(2 * np.pi * 390 * q) * .6) * np.exp(-q * 170) * dice.uniform(.8, 1.1)
        at += gap; gap = max(.026, gap * .985)
    return x * np.minimum(1, t / .03) * np.minimum(1, (sec - t) / .10)


if __name__ == "__main__":
    save("place_water", water(), .55)
    save("place_brush", brush(), .5)
    save("place_motor", motor(), .5)
    save("place_fire", fire(), .7)
    save("knock_glass", glass(), .85)
    save("knock_wrench", wrench(), .6)
