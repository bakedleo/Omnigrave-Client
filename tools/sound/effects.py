"""Makes the short sounds of duels and menus into data/sound: python3 tools/sound/effects.py [name ...]"""
import os, sys
from multiprocessing import Pool
from scipy.io import wavfile
from synth import *
import synth

OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'data', 'sound')
def mix(s, *layers):
    y = np.zeros(n_of(s))
    for x, at, g in layers: add(y, x, at, g)
    return y
def mono_room(x, seconds, wet, dark=5200): return room(x, seconds, wet, dark).mean(1)
def thud(s, f, to, soft=.003): return tone(s, curve(s, [(0, f), (s * .35, to), (s, to * .9)])) * shape(s, soft, s * .8)
def crack(s, lo=900, hi=5200, attack=.001): return band(noise(s), lo, hi) * shape(s, attack, s * .6)
def sparkle(s, notes, every, length=.9, up=True):
    y = np.zeros(n_of(s))
    for i, m in enumerate(notes if up else notes[::-1]): add(y, bell(length, hz(m), ((1, 1, 1), (2.0, .25, .6), (4.02, .1, .3)), .003), i * every + between(0, .008), 1 - .05 * i)
    return y
def whoosh(s, a, b, peak=.4, width=.4): return swept(s, curve(s, [(0, a), (s * peak, b), (s, a * .8)]), width) * np.sin(np.pi * np.clip(t_of(s) / s, 0, 1) ** (np.log(.5) / np.log(peak))) ** 2
def rise(s, a, b, width=.3): return swept(s, np.geomspace(a, b, n_of(s)), width) * (t_of(s) / s) ** 1.6

E = {}
def sound(folder, takes=1, peak=.8):
    def keep(f): E[f.__name__.rstrip('_')] = (f, folder, takes, peak); return f
    return keep

# ---- menus ----
@sound('menu')
def notice(): return mono_room(mix(.9, (bell(.8, hz(76), ((1, 1, 1), (2, .3, .5), (3, .1, .3))), 0, .7), (bell(.8, hz(81), ((1, 1, 1), (2, .3, .5), (3, .1, .3))), .11, .8)), .7, .2)
@sound('menu')
def knock(): return mono_room(mix(.8, *[(struck(.22, 310 + 25 * i, ((1, 1, 1), (2.7, .4, .5), (5.1, .15, .3)), .3), .13 * i, .8 + .2 * (i == 2)) for i in range(3)]), .5, .18)
@sound('menu')
def wrong(): return mix(.34, (low(tone(.16, hz(55), 0, 5, [(k, 1 / k) for k in (1, 2, 3, 5)]), 1500) * shape(.16, .004, .14, 3), 0, .5), (low(tone(.18, hz(51), 0, 5, [(k, 1 / k) for k in (1, 2, 3, 5)]), 1300) * shape(.18, .004, .16, 3), .13, .5))
@sound('menu', 2)
def tick(): return mix(.08, (bell(.06, 1900, ((1, 1, .5), (2.3, .4, .3)), .0005), 0, .5), (crack(.012, 2500, 9000), 0, .4))

# ---- cards ----
@sound('cards', 3)
def flip(): return mix(.34, (whoosh(.2, 900, 3000, .5), 0, .8), (crack(.05, 1500, 8000), .13, .5), (thud(.08, 230, 150), .16, .5), (crack(.04, 500, 2200), .16, .7))
@sound('cards', 3)
def tuck(): return mix(.3, (whoosh(.2, 700, 1900, .35), 0, .9), (thud(.07, 190, 140), .15, .4), (crack(.03, 400, 1700), .15, .5))
@sound('cards', 2)
def reveal(): return mono_room(mix(.8, (whoosh(.22, 900, 3400, .5), 0, .7), (crack(.04, 1500, 7000), .12, .4), (sparkle(.6, [81, 88], .05, .5), .14, .22)), .6, .2)
@sound('cards', 2)
def bounce(): return mix(.42, (whoosh(.34, 500, 2900, .7), 0, 1), (crack(.03, 1500, 6000), .28, .3))
@sound('cards', 2)
def mill(): return mix(.5, *[(mix(.14, (whoosh(.12, 900, 2600, .4), 0, .7), (crack(.02, 700, 3000), .07, .5)), .07 * i, between(.7, 1)) for i in range(5)])

# ---- fights ----
@sound('fight', 3)
def lunge(): return mix(.5, (whoosh(.42, 260, 1500, .62, .5), 0, 1), (whoosh(.3, 1800, 5200, .6), .08, .25), (thud(.3, 95, 70, .1), .05, .3))
@sound('fight', 3)
def heavy(): return np.tanh(1.5 * mono_room(mix(1.1, (thud(.5, 150, 46), 0, 1), (crack(.09, 500, 5000), 0, .9), (band(noise(.5), 80, 420) * shape(.5, .004, .35), 0, .9), (crack(.25, 1800, 7000), .015, .2)), .7, .22, 3000))
@sound('fight', 2)
def life(): return np.tanh(1.3 * mono_room(mix(1.3, (thud(.7, 120, 40), 0, 1), (thud(.35, 210, 90), .02, .5), (crack(.12, 300, 2600), 0, .9), (low(tone(.8, hz(38), .004, 6, [(k, 1 / k) for k in range(1, 9)]), 700) * shape(.8, .02, .6), .03, .45)), 1, .28, 2600))
@sound('fight', 3)
def break_(): return mono_room(mix(1.2, (crack(.07, 900, 8000), 0, 1), (thud(.3, 180, 70), 0, .6), *[(bell(between(.12, .4), between(1500, 5200), ((1, 1, 1), (1.47, .6, .7), (2.3, .3, .5)), .0008), between(.01, .3), between(.08, .22)) for _ in range(16)], *[(crack(.03, 1200, 6000), between(.02, .32), between(.1, .35)) for _ in range(9)]), .8, .22)
@sound('fight', 2)
def block(): return mono_room(mix(.9, (bell(.7, 420, ((1, 1, .7), (1.52, .7, .6), (2.74, .5, .5), (4.1, .35, .35), (6.3, .2, .2)), .0008), 0, .5), (thud(.2, 210, 120), 0, .7), (crack(.05, 1200, 7000), 0, .7)), .7, .2)
@sound('fight')
def finish(): 
    s = 3.2
    return np.tanh(1.4 * mono_room(mix(s, (rise(.5, 300, 5200), 0, .5), (thud(1.4, 130, 32), .5, 1.1), (crack(.16, 300, 7000), .5, 1), (band(noise(1.3), 60, 500) * shape(1.3, .004, .9), .5, .9), (swell(pad(2.2, hz(38), 900), .02, 1.9), .5, .8), (swell(pad(2.2, hz(45), 1200), .05, 1.8), .52, .5), (sparkle(1.6, [74, 81, 86, 93], .06, 1.3), .6, .1)), 2, .32, 3600))

# ---- abilities ----
@sound('magic', 2)
def summon(): return mono_room(mix(1.7, (rise(.32, 400, 3800), 0, .5), (thud(.4, 140, 62), .3, .7), (swell(pad(1.1, hz(50), 1600) + pad(1.1, hz(57), 1600) + .7 * pad(1.1, hz(62), 2000), .05, .8), .28, .5), (sparkle(1, [74, 81, 86], .05, .8), .3, .2), (crack(.05, 700, 4000), .3, .4)), 1.2, .28)
@sound('magic')
def awaken(): return mono_room(mix(3, (rise(.7, 200, 4600), 0, .55), (swell(pad(.8, hz(38), 700), .6, .1), 0, .5), (thud(.9, 120, 40), .7, 1), (crack(.1, 400, 6000), .7, .6), (swell(sum(pad(1.9, hz(m), 2200) for m in (50, 57, 62, 66)), .06, 1.5), .7, .45), (sparkle(1.6, [74, 78, 81, 86, 90, 93], .07, 1.2), .74, .22)), 1.9, .32)
@sound('magic')
def forge(): return mono_room(mix(2.4, *[(mix(.9, (bell(.9, 620 * f, ((1, 1, .8), (1.51, .6, .7), (2.41, .6, .55), (3.9, .4, .4), (5.7, .3, .25)), .0006), 0, .45), (thud(.18, 240, 120), 0, .6), (crack(.03, 1500, 9000), 0, .6)), at, g) for at, f, g in ((0, 1, .6), (.24, 1.06, .75), (.52, 1.335, 1))], (sparkle(1.4, [81, 85, 88, 93], .08, 1.1), .56, .16)), 1.6, .3)
@sound('magic', 2)
def spell(): return mono_room(mix(1.3, (whoosh(.7, 600, 3600, .45), 0, .6), (sparkle(1.1, [69, 76, 81, 85], .055, .8), .06, .3), (swell(pad(.9, hz(57), 1500), .15, .6), 0, .35)), 1.1, .3)
@sound('magic', 2)
def trap(): return mono_room(mix(1.2, (crack(.03, 900, 6000), 0, .8), (bell(.3, 880, ((1, 1, .4), (2.7, .5, .3)), .0006), .012, .25), (whoosh(.5, 2600, 500, .2), .03, .6), (swell(pad(.9, hz(44), 900) + pad(.9, hz(50), 900), .03, .7), .05, .7), (thud(.3, 130, 60), .03, .6)), .9, .26, 3200)
@sound('magic', 2)
def negate(): return mono_room(mix(1, (tone(.5, np.geomspace(700, 90, n_of(.5)), 0, 5, ((1, 1), (2.01, .4), (3.02, .2))) * shape(.5, .01, .45, 3), 0, .5), (whoosh(.45, 3600, 400, .15), 0, .6), (thud(.3, 110, 50), .3, .7), (crack(.05, 300, 1800), .3, .5)), .7, .22, 2600)
@sound('magic', 2)
def heal(): return mono_room(mix(1.8, *[(flute(.55, hz(m), .05) * shape(.55, .06, .5, 2.5), .13 * i, .35) for i, m in enumerate((69, 73, 76, 81))], (sparkle(1.4, [81, 85, 88, 93], .13, 1), .02, .22)), 1.5, .34)
@sound('magic', 2)
def boost(): return mono_room(mix(1, *[(bell(.5, hz(m), ((1, 1, 1), (2, .5, .6), (3, .25, .4))), .07 * i, .3 + .1 * i) for i, m in enumerate((62, 69, 74))], (rise(.3, 500, 3500), 0, .35)), .8, .24)
@sound('magic', 2)
def weaken(): return mono_room(mix(1, *[(low(bell(.5, hz(m), ((1, 1, 1), (2, .5, .6), (3, .25, .4))), 2400), .08 * i, .45) for i, m in enumerate((68, 63, 56))], (whoosh(.45, 2400, 500, .15), 0, .4)), .8, .24, 3000)
@sound('magic', 2)
def banish(): return mono_room(mix(1.5, (rise(.6, 300, 6500)[::1], 0, .6), (sparkle(.6, [93, 88, 81, 76], .06, .5), .25, .2), (swell(pad(.8, hz(53), 1300), .5, .06), 0, .5), (crack(.02, 3000, 12000), .6, .4)), 1.3, .36)
@sound('magic', 3)
def gem(): return mono_room(mix(.8, (bell(.6, hz(88 + int(between(0, 2.99)) * 2), ((1, 1, 1), (2.76, .3, .4), (5.4, .15, .2)), .001), 0, .5), (bell(.5, hz(95), ((1, 1, 1), (2.76, .2, .3)), .001), .05, .25), (crack(.012, 3000, 11000), 0, .3)), .6, .2)
@sound('magic', 2)
def counter(): return mix(.3, (struck(.2, 560, ((1, 1, .6), (2.8, .5, .4), (5.2, .2, .2)), .4), 0, .7), (thud(.08, 260, 180), 0, .5))
@sound('magic', 2)
def key(): return mono_room(mix(.8, (rise(.18, 900, 5000), 0, .3), (bell(.6, hz(74), ((1, 1, 1), (2, .4, .6), (3.01, .2, .4))), .08, .45), (bell(.6, hz(78), ((1, 1, 1), (2, .4, .6), (3.01, .2, .4))), .15, .45)), .8, .25)
# The seven kinds of power a card may have.
@sound('magic', 2)
def fire(): return mono_room(mix(1.3, (whoosh(.9, 220, 1300, .28, .6), 0, 1.2), (band(noise(.9), 60, 260) * shape(.9, .08, .6), 0, .9), *[(crack(.02, 1200, 7000), between(.1, 1), between(.15, .5)) for _ in range(16)]), .7, .18, 3600)
@sound('magic', 2)
def water(): 
    def drop(): a = between(420, 1500); d = between(.05, .12); return tone(d, np.geomspace(a, a * between(1.3, 2), n_of(d))) * shape(d, .004, d * .7)
    return mono_room(mix(1.3, (whoosh(.8, 500, 2300, .3, .5), 0, .8), (band(noise(.5), 200, 900) * shape(.5, .02, .3), .05, .5), *[(drop(), between(.05, .95), between(.08, .25)) for _ in range(18)]), .8, .22)
@sound('magic', 2)
def wind(): return mono_room(mix(1.3, (whoosh(1.1, 500, 2700, .42, .25), 0, 1), (whoosh(.8, 1100, 4400, .5, .2), .18, .4), (tone(1, curve(1, [(0, 500), (.5, 830), (1, 560)]), .01, 7) * np.sin(np.pi * t_of(1)) ** 2, .1, .05)), .9, .24)
@sound('magic', 2)
def earth(): return np.tanh(1.3 * mono_room(mix(1.2, (thud(.8, 100, 36), 0, 1.1), (band(noise(.9), 50, 330) * shape(.9, .01, .6), 0, 1), *[(mix(.06, (crack(.05, 250, 1800), 0, 1)), between(.02, .7), between(.2, .6)) for _ in range(12)]), .7, .18, 2400))
@sound('magic', 2)
def light(): return mono_room(mix(1.6, (sparkle(1.4, [81, 86, 88, 93, 98], .05, 1.1), 0, .3), (swell(pad(1.2, hz(62), 3600) + pad(1.2, hz(69), 3600), .12, .9), 0, .4), (rise(.25, 1500, 8000), 0, .25)), 1.6, .36, 8000)
@sound('magic', 2)
def dark(): return mono_room(mix(1.6, (swell(pad(1.3, hz(37), 620) + pad(1.3, hz(43), 620) + .6 * pad(1.3, hz(49), 700), .08, 1), 0, 1), (whoosh(1.1, 900, 240, .2, .5), 0, .7), (tone(1.1, np.geomspace(190, 70, n_of(1.1)), .03, 6) * shape(1.1, .05, .9, 3), 0, .4)), 1.4, .3, 2200)
@sound('magic', 2)
def void(): return mono_room(mix(1.6, (tone(1.2, np.geomspace(420, 46, n_of(1.2)), .02, 9, ((1, 1), (1.41, .5), (2.7, .2))) * shape(1.2, .02, 1, 3), 0, .6), (rise(.5, 5200, 300), 0, .6), (thud(.6, 80, 34), .48, .9), (sparkle(.8, [92, 87, 81], .11, .5), .5, .07)), 1.5, .34, 3000)

# ---- coin and dice ----
@sound('cards')
def coin():
    y = np.zeros(n_of(.95)); ring = ((1, 1, 1), (2.32, .7, .7), (4.25, .4, .5), (6.6, .2, .3))
    add(y, bell(.6, 2350, ring, .0006), 0, .5); add(y, crack(.01, 2000, 9000), 0, .5); at = .05
    while at < .85: add(y, whoosh(.05, 1500, 3200, .5), at, .22); add(y, bell(.12, 2350, ring, .002), at, .06); at += .062
    return y
@sound('cards', 2)
def coinland():
    y = np.zeros(n_of(1)); ring = ((1, 1, 1), (2.32, .7, .7), (4.25, .4, .5), (6.6, .2, .3)); at, gap, g = 0, .2, .7
    while gap > .018: add(y, bell(.25, 2350 * between(.98, 1.02), ring, .0006), at, g * .5); add(y, thud(.05, 300, 200), at, g * .5); add(y, crack(.012, 1500, 8000), at, g * .6); at += gap; gap *= .76; g *= .82
    return y
@sound('cards', 2)
def dice():
    y = np.zeros(n_of(.95)); at, gap, g = 0, .13, .9
    while gap > .03: add(y, struck(.07, between(900, 1500), ((1, 1, .6), (2.2, .6, .4), (3.7, .3, .3)), .7), at, g * .6); add(y, thud(.06, 260, 190), at, g * .5); at += gap * between(.6, 1.2); gap *= .88; g *= .87
    return y

@sound('cards', peak=.5)
def friction():
    # A card pushed over cloth, as long as the hand moves: it runs round.
    x = (band(noise(2.6), 420, 1900) + .35 * band(noise(2.6), 2200, 6000)) * wander(2.6, 14, .65, 1); return loop(np.stack([x, x], 1), .6)[:, 0]

def make(name):
    f, folder, takes, peak = E[name]; at = os.path.join(OUT, folder); os.makedirs(at, exist_ok=True); done = []
    for i in range(takes):
        synth.seed(sum(map(ord, name)) * 31 + i); y = f() if name == 'friction' else trim(high(f(), 35)); y *= peak / np.abs(y).max()
        wavfile.write(os.path.join(at, name + (str(i + 1) if takes > 1 else '') + '.wav'), SR, (y * 32767).astype(np.int16)); done.append(len(y) / SR)
    return f'{folder}/{name} x{takes} {max(done):.2f}s {loudness(y):.1f}'
if __name__ == '__main__':
    with Pool() as p:
        for line in p.imap(make, sys.argv[1:] or list(E)): print(line)
