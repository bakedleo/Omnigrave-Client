"""Small sound workshop: noise, strings, bells, reeds and rooms, all worked out here. Nothing is recorded or taken from anywhere."""
import numpy as np
from scipy.signal import butter, sosfilt, lfilter, fftconvolve

SR = 44100
rng = np.random.default_rng(7)

def seed(n):
    global rng
    rng = np.random.default_rng(n)

def between(a, b): return float(rng.uniform(a, b))
def n_of(s): return max(1, int(round(s * SR)))
def t_of(s): return np.arange(n_of(s)) / SR
def noise(s): return rng.standard_normal(n_of(s)) * .33
def hz(midi): return 440 * 2 ** ((midi - 69) / 12)

def band(x, lo, hi, order=2): return sosfilt(butter(order, [lo, min(hi, SR * .49)], 'band', fs=SR, output='sos'), x)
def low(x, f, order=2): return sosfilt(butter(order, f, 'low', fs=SR, output='sos'), x)
def high(x, f, order=2): return sosfilt(butter(order, f, 'high', fs=SR, output='sos'), x)

def shape(s, attack, decay, curve=5.0):
    """Rises in `attack` seconds, then dies away until `s`."""
    t = t_of(s); a = np.clip(t / max(attack, 1e-4), 0, 1)
    d = np.exp(-curve * np.clip(t - attack, 0, None) / max(decay, 1e-4))
    return np.sin(a * np.pi / 2) ** 2 * d * np.clip((s - t) / .008, 0, 1)

def curve(s, points):
    """A line through (second, value) points."""
    return np.interp(t_of(s), [p[0] for p in points], [p[1] for p in points])

def swept(s, f, width=.35, bands=22, lo=60, hi=12000):
    """Noise whose middle frequency follows `f` (an array or a number): wind, breath, whooshes."""
    f = np.broadcast_to(np.asarray(f, float), (n_of(s),)); x = noise(s); out = np.zeros_like(x)
    centres = np.geomspace(lo, hi, bands); step = np.log(centres[1] / centres[0])
    for c in centres:
        w = np.exp(-.5 * ((np.log(f) - np.log(c)) / max(width, step * .7)) ** 2)
        if w.max() > .01: out += band(x, c * np.exp(-step / 2), c * np.exp(step / 2), 1) * w
    return out

def tone(s, f, vib=0, rate=5, parts=((1, 1),), drift=0):
    f = np.broadcast_to(np.asarray(f, float), (n_of(s),))
    w = f * (1 + vib * np.sin(2 * np.pi * rate * t_of(s) + between(0, 6)) + drift * wander(s, .7))
    p = 2 * np.pi * np.cumsum(w) / SR
    return sum(a * np.sin(p * k + between(0, 6.28)) for k, a in parts if f.max() * k < SR * .45)

def wander(s, rate, lo=-1, hi=1):
    """A slow line that never repeats."""
    k = max(4, int(s * rate) + 4); y = rng.uniform(-1, 1, k); x = np.linspace(0, k - 3, n_of(s)); i = x.astype(int); u = x - i; u = u * u * (3 - 2 * u)
    return lo + (hi - lo) * (.5 + .5 * (y[i] * (1 - u) + y[i + 1] * u))

def ring_wander(s, rate, lo=-1, hi=1):
    """The same, but its end meets its start."""
    k = max(4, int(s * rate)); y = rng.uniform(-1, 1, k); x = np.linspace(0, k, n_of(s), endpoint=False); i = x.astype(int); u = x - i; u = u * u * (3 - 2 * u)
    return lo + (hi - lo) * (.5 + .5 * (y[i % k] * (1 - u) + y[(i + 1) % k] * u))

def bell(s, f, parts=((1, 1, 1), (2.76, .5, .6), (5.4, .25, .35), (8.9, .12, .2)), attack=.002, curve_=5):
    return sum(a * np.sin(2 * np.pi * f * k * t_of(s) + between(0, 6)) * shape(s, attack, s * d, curve_) for k, a, d in parts if f * k < 17000)

def string(s, f, bright=.5, hold=.997, pluck=.18, soft=0):
    """A plucked string: a burst that runs round a loop and loses its edge."""
    period = SR / f - .5; n = int(period); u = period - n
    x = np.zeros(n_of(s)); burst = rng.uniform(-1, 1, n + 1)
    burst = lfilter([bright], [1, bright - 1], burst); at = max(1, int(n * pluck)); burst = burst - np.roll(burst, at); burst -= burst.mean()
    x[:min(len(burst), len(x))] = burst[:len(x)]
    if soft: x = low(x, soft)
    g = hold ** (220 / f) if f > 220 else hold
    a = np.zeros(n + 3); a[0] = 1; a[n] = -g * .5 * (1 - u); a[n + 1] = -g * .5; a[n + 2] = -g * .5 * u
    y = lfilter([1], a, x)
    return high(y, 40) * np.clip((s - t_of(s)) / .06, 0, 1) / (np.abs(y).max() + 1e-9)

def struck(s, f, parts=((1, 1, 1), (3.93, .3, .35), (9.2, .1, .15)), click=.12):
    y = bell(s, f, parts, .001, 6); c = band(noise(s), 900, 5200) * shape(s, .001, .02)
    return y + click * c

def reed(s, f, dark=2400, beat=.004, vib=.002):
    """A small bellows organ: two reeds a hair apart."""
    parts = [(k, 1 / k ** .9) for k in range(1, 16)]
    y = tone(s, f, vib, 4.6, parts) + tone(s, f * (1 + beat), vib, 4.2, parts)
    return low(y, dark) * .3

def flute(s, f, breath=.10, vib=.006):
    v = np.clip(t_of(s) / .5, 0, 1) * vib; t = t_of(s)
    p = 2 * np.pi * np.cumsum(f * (1 + v * np.sin(2 * np.pi * 4.7 * t))) / SR
    y = np.sin(p) + .22 * np.sin(2 * p + .4) + .1 * np.sin(3 * p) + .03 * np.sin(4 * p)
    return y + breath * band(noise(s), max(200, f * .9), min(9000, f * 3.2))

def pad(s, f, dark=900, voices=5, spread=.0045):
    y = np.zeros(n_of(s))
    for i in range(voices):
        y += tone(s, f * (1 + spread * (i - (voices - 1) / 2) / voices * 2), .0012, between(.1, .4), [(k, 1 / k ** 1.3) for k in range(1, 9)])
    return low(y, dark) / voices

def bow(s, f, dark=1900):
    t = t_of(s); v = np.clip((t - .25) / .5, 0, 1) * .005
    y = tone(s, f * (1 + v * np.sin(2 * np.pi * 5.2 * t)), 0, 5, [(k, 1 / k) for k in range(1, 18)], .0012)
    y = low(y, dark) + .5 * band(y, 350, 700) + .02 * band(noise(s), 1500, 5000)
    return y * .4

def swell(y, attack, release):
    t = np.arange(len(y)) / SR; s = len(y) / SR
    return y * np.sin(np.clip(t / attack, 0, 1) * np.pi / 2) ** 2 * np.sin(np.clip((s - t) / release, 0, 1) * np.pi / 2) ** 2

def pan(x, p):
    a = (p + 1) * np.pi / 4
    return np.stack([x * np.cos(a), x * np.sin(a)], 1)

def add(to, x, at, gain=1.0, p=0.0, wrap=False):
    """Lays a sound on a tape at a second. With `wrap` what runs over the end goes on at the start."""
    x = (pan(x, p) if x.ndim == 1 and to.ndim == 2 else x) * gain; i = max(0, int(at * SR))
    if wrap:
        while len(x):
            i %= len(to); k = min(len(x), len(to) - i); to[i:i + k] += x[:k]; x = x[k:]; i += k
    elif i < len(to):
        k = min(len(x), len(to) - i); to[i:i + k] += x[:k]

def room(x, seconds=1.6, wet=.25, dark=5200, early=.012, wrap=False):
    """The same sound in a room. With `wrap` the tail runs into the start, for loops."""
    if x.ndim == 1: x = np.stack([x, x], 1)
    k = n_of(seconds); t = np.arange(k) / SR; out = []
    for side in range(2):
        r = rng.standard_normal(k) * np.exp(-6.9 * t / seconds); r = low(r, dark, 1); r[:n_of(early)] *= np.linspace(0, 1, n_of(early)) ** 2
        r /= np.sqrt((r ** 2).sum()); y = fftconvolve(high(x[:, side], 120, 1), r)
        if wrap:
            z = y[:len(x)].copy(); rest = y[len(x):]; z[:len(rest)] += rest[:len(z)]; out.append(z)
        else: out.append(y)
    y = np.stack(out, 1); dry = np.zeros_like(y); dry[:len(x)] = x
    return dry * (1 - wet * .5) + y * wet

def loop(x, over):
    """Makes a tape run round: its last `over` seconds melt into its first."""
    k = n_of(over); u = np.linspace(0, 1, k)[:, None] * np.pi / 2; y = x[:-k].copy()
    y[:k] = x[:k] * np.sin(u) + x[-k:] * np.cos(u)
    return y

def loudness(x):
    """Loudness as the ear weighs it (close to LUFS, no gate)."""
    if x.ndim == 1: x = np.stack([x, x], 1)
    y = lfilter([1.53512, -2.69170, 1.19839], [1, -1.69066, .73248], x, axis=0); y = lfilter([1, -2, 1], [1, -1.99005, .99007], y, axis=0)
    return -.691 + 10 * np.log10((y ** 2).mean(0).sum() + 1e-12)

def trim(x, floor=.0015, tail=.01):
    """No silence before the first sound, so it starts at once, and none after the last."""
    a = np.abs(x) if x.ndim == 1 else np.abs(x).max(1); on = np.nonzero(a > floor * a.max())[0]
    i = max(0, on[0] - 20); j = min(len(x), on[-1] + n_of(tail)); y = x[i:j].copy(); k = min(n_of(.004), len(y))
    e = np.linspace(1, 0, k); y[-k:] = (y[-k:].T * e).T
    return y
