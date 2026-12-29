"""Makes what is heard around the table in each arena: one long loop (bed.ogg) and single sounds. python3 tools/sound/places.py [arena ...]"""
import os, subprocess, sys
from multiprocessing import Pool
from effects import mix, mono_room, thud, crack, sparkle, whoosh, OUT
from synth import *
import synth
from scipy.io import wavfile

LONG, OVER = 48, 4
def tape(): return np.zeros((n_of(LONG + OVER), 2))
def air(f, q, level, rate=.12):
    """Two sides of moving air, each with a breath of its own."""
    s = LONG + OVER
    return level * np.stack([band(noise(s), f / (1 + q), f * (1 + q)) * wander(s, rate, .45, 1) for _ in range(2)], 1)
def gusts(f0, f1, level, rate=.12):
    s = LONG + OVER; w = wander(s, rate, 0, 1); f = f0 * (f1 / f0) ** w
    return level * np.stack([swept(s, f, .5) * (.25 + .75 * w ** 1.5) for _ in range(2)], 1)
def scatter(to, make, every, gain=(.5, 1), wide=.9, start=0):
    at = start + between(0, every)
    while at < LONG + OVER - .5: add(to, make(), at, between(*gain), between(-wide, wide)); at += every * between(.4, 1.6)
def far(x, seconds=1.4, wet=.6, dark=2200): return room(x, seconds, wet, dark).mean(1)

def bubble(): a = between(480, 1700); d = between(.03, .09); return tone(d, np.geomspace(a, a * between(1.2, 1.8), n_of(d))) * shape(d, .004, d * .6)
def pop(): return crack(between(.008, .035), between(700, 1500), between(3000, 7500))
def snap(): return mix(.16, (pop(), 0, 1), (thud(.05, between(300, 520), 200), 0, .3), *[(pop(), between(.02, .14), between(.1, .5)) for _ in range(3)])
def flames(level):
    s = LONG + OVER; y = tape()
    y += level * np.stack([band(noise(s), 70, 420) * wander(s, 5, .3, 1) * wander(s, .3, .6, 1) for _ in range(2)], 1)
    y += level * .16 * np.stack([band(noise(s), 900, 4200) * wander(s, 11, 0, 1) ** 2 for _ in range(2)], 1)
    return y
def cricket(f, chirps=3):
    d = .035; y = np.zeros(n_of(chirps * .055 + .05))
    for i in range(chirps): add(y, np.sin(2 * np.pi * f * t_of(d)) * np.sin(np.pi * t_of(d) / d) ** 2 * (.6 + .4 * np.sin(2 * np.pi * 180 * t_of(d))), i * .055)
    return y
def step(dark=2600): return mix(.16, (thud(.07, between(150, 190), 90), 0, .6), (low(crack(.05, 300, 3000), dark), 0, .6), (low(crack(.04, 500, 4000), dark), .055, .25))
def bird(notes, d=.09, gap=.12):
    y = np.zeros(n_of(len(notes) * gap + .3))
    for i, (a, b) in enumerate(notes): add(y, tone(d, np.geomspace(a, b, n_of(d)), .01, 30, ((1, 1), (2, .12))) * np.sin(np.pi * t_of(d) / d) ** 1.5, i * gap)
    return y
def creak(s, f, tight=1.0):
    """Timber that gives: little jerks whose pace and pitch wander."""
    y = np.zeros(n_of(s)); at = 0; w = wander(s, 3, .6, 1.5)
    while at < s - .06:
        k = w[int(at * SR)]; add(y, bell(.05, f * k, ((1, 1, .6), (2.3, .6, .4), (3.9, .35, .3), (6.1, .15, .2)), .0008), at, between(.5, 1) * np.sin(np.pi * at / s)); at += .0135 / k / tight * between(.8, 1.25)
    return low(y, 3600)
def murmur(s, voices=5, dark=700):
    """A few people talking behind a wall: no words, only the rise and fall."""
    y = np.zeros(n_of(s))
    for _ in range(voices):
        f = between(95, 210) * (1 + .12 * wander(s, 1.6)); v = tone(s, f, .01, 5, [(k, 1 / k) for k in range(1, 14)])
        talk = np.clip(wander(s, 4.4, -.5, 1), 0, 1) * np.clip(wander(s, .35, -.7, 1.3), 0, 1)
        y += (band(v, 300, 620, 1) * wander(s, 5, .2, 1) + band(v, 750, 1500, 1) * wander(s, 6, 0, .6)) * talk
    return low(y, dark, 2)

B, S = {}, {}
def place(f): B[f.__name__] = f; return f
def sound(arena, takes=2):
    def keep(f): S[(arena, f.__name__.split('_', 1)[1])] = (f, takes); return f
    return keep

# ---- Moonwell Shrine: a wood at night, falls behind it, water at the bank ----
@place
def moonwell():
    y = air(300, .5, .22) + air(1250, .5, .15) + air(3700, .4, .035) + gusts(420, 1300, .10)
    scatter(y, bubble, .16, (.006, .028), .8)
    for f, p, g in ((4150, -.7, .016), (4480, .6, .012), (3890, .1, .007)):
        at = between(0, 1)
        while at < LONG + OVER - .5: add(y, cricket(f * between(.995, 1.005)), at, g * between(.6, 1), p); at += between(.55, .8) if rng_next() > .1 else between(2, 5)
    return y
def rng_next(): return synth.between(0, 1)
@sound('moonwell', 2)
def m_owl(): 
    y = np.zeros(n_of(2.3))
    for at, d, g in ((0, .3, .8), (.52, .14, .5), (.74, .75, 1)): add(y, flute(d, 372 * between(.985, 1.015), .05, .012) * np.sin(np.pi * t_of(d) / d) ** .8, at, g)
    return far(low(y, 1500), 2.2, .5)
@sound('moonwell', 3)
def m_bird(): f = between(2100, 2900); return far(bird([(f, f * between(.8, 1.25)), (f * 1.16, f * 1.3), (f * .92, f * 1.1), (f * 1.05, f * .9)][:int(between(2, 4.9))]), 1.6, .45, 6000)
@sound('moonwell', 2)
def m_koi(): return mono_room(mix(.9, (whoosh(.22, 600, 2100, .3), 0, .8), (thud(.12, 180, 90), .02, .5), *[(bubble(), between(.05, .7), between(.1, .3)) for _ in range(9)]), .9, .25)
@sound('moonwell', 2)
def m_chime(): return far(mix(3.4, *[(bell(2.4, hz(m), ((1, 1, 1), (2.76, .35, .4), (5.4, .12, .2)), .002), between(0, 1), between(.3, .8)) for m in (86, 89, 93, 81)]), 2, .4, 7000)

# ---- Cinder Sanctum: a forge temple over lava ----
@place
def cinder():
    s = LONG + OVER; y = air(78, .45, .20) + air(210, .5, .26) + air(900, .5, .07) + flames(.26)
    y += .035 * np.stack([tone(s, 46.2, 0, 1, ((1, .6), (2, 1), (3, .7), (4, .3)), .01) * wander(s, .2, .3, 1) for _ in range(2)], 1)
    scatter(y, pop, .5, (.02, .10)); scatter(y, blurp, 2.6, (.05, .16)); return y
def blurp(): d = between(.14, .3); return low(tone(d, np.geomspace(between(55, 90), between(130, 210), n_of(d))) * shape(d, .03, d * .7, 3) + .4 * band(noise(d), 100, 500) * shape(d, .05, d * .4), 700)
@sound('cinder', 3)
def c_blurp(): return mono_room(mix(1, (blurp(), 0, 1), (blurp(), between(.15, .3), .6), (whoosh(.4, 300, 900, .3), .05, .3)), 1.4, .3, 1800)
@sound('cinder', 3)
def c_ember(): return mono_room(mix(.8, (snap(), 0, 1), *[(pop(), between(.05, .7), between(.1, .5)) for _ in range(9)]), .9, .25)
@sound('cinder', 2)
def c_burst(): return np.tanh(1.3 * mono_room(mix(3, (whoosh(2.4, 110, 520, .2, .7), 0, 1.4), (band(noise(2.4), 45, 190) * shape(2.4, .18, 1.9, 4), 0, 1.4), (thud(.8, 70, 34), .1, .8), *[(pop(), between(.2, 2.2), between(.08, .35)) for _ in range(26)]), 2, .3, 2600))
@sound('cinder', 2)
def c_anvil(): return far(mix(1.5, *[(mix(.8, (bell(.8, 840 * between(.99, 1.01), ((1, 1, .8), (1.51, .6, .7), (2.41, .5, .5), (3.9, .3, .3)), .0006), 0, .5), (thud(.1, 240, 140), 0, .5)), i * .42, g) for i, g in enumerate((1, .6, .8)[:int(between(2, 3.9))])]), 2.6, .75, 2400)
@sound('cinder', 2)
def c_stones(): return far(mix(1.6, *[(mix(.12, (crack(.05, 300, 2600), 0, .8), (thud(.08, between(120, 260), 80), 0, .6)), i * .11 * between(.7, 1.4), .9 ** i) for i in range(11)]), 2.2, .5, 2600)

# ---- Lanternwick Inn: a small town in the evening ----
@place
def lanternwick():
    y = air(230, .5, .20) + air(480, .4, .07) + gusts(380, 1050, .06)
    y += .085 * np.stack([low(murmur(LONG + OVER, 6), 620), low(murmur(LONG + OVER, 6), 620)], 1)
    for f, p in ((3600, .8), (3950, -.8)): scatter_line(y, lambda f=f: cricket(f, 4), .95, .008, p)
    scatter(y, lambda: far(step(1800), .5, .3), 2.4, (.02, .05)); return y
def scatter_line(y, make, every, g, p):
    at = between(0, 1)
    while at < LONG + OVER - .5: add(y, make(), at, g * between(.6, 1), p); at += every * between(.9, 1.1) if between(0, 1) > .08 else between(3, 7)
@sound('lanternwick', 3)
def l_steps(): n = int(between(4, 7.9)); return mono_room(mix(n * .52 + .4, *[(step(), i * .5 + between(-.02, .02), (.5 + .5 * np.sin(np.pi * (i + .5) / n))) for i in range(n)]), .5, .25, 3000)
@sound('lanternwick', 3)
def l_clink(): return mono_room(mix(.9, *[(bell(.7, between(1050, 1250), ((1, 1, 1), (1.81, .5, .6), (2.88, .4, .5), (4.4, .15, .3)), .0006), at, g) for at, g in ((0, .8), (between(.09, .2), .5))], (thud(.06, 300, 220), 0, .4)), .8, .25)
@sound('lanternwick', 2)
def l_door(): return mono_room(mix(1.7, (creak(.8, 420, .8), 0, .5), (thud(.2, 130, 70), 1.0, .9), (crack(.05, 500, 3200), 1.0, .6), (crack(.03, 1200, 5000), 1.09, .4)), .7, .25, 2600)
@sound('lanternwick', 2)
def l_bell(): return far(mix(5.2, *[(bell(3, 392 * k, ((.5, .4, 1), (1, 1, .9), (1.19, .45, .6), (1.5, .3, .5), (2, .5, .5), (2.74, .2, .3)), .003, 4), at, g) for at, k, g in ((0, 1, 1), (1.6, .84, .9))]), 2.8, .7, 2400)
@sound('lanternwick', 2)
def l_laugh():
    y = murmur(1.8, 4, 1200) * 1.5; t = t_of(1.8); return far(y * (.4 + .6 * np.clip(np.sin(2 * np.pi * 5 * t), 0, 1)) * np.sin(np.pi * t / 1.8), 1, .4, 1600)

# ---- Pearlwater Reef: a cave under the sea ----
@place
def pearlwater():
    s = LONG + OVER; y = air(110, .5, .45) + air(340, .4, .13) + air(800, .4, .03)
    for side in (-1, 1): add(y, low(noise(s), 240) * wander(s, .3, .1, .8), 0, .45, side * .8)
    scatter(y, lambda: mix(.7, *[(bubble(), i * .07 * between(.7, 1.3), .9 ** i) for i in range(int(between(3, 8)))]), 1.9, (.010, .045))
    scatter(y, lambda: low(pop(), 5000), .3, (.004, .014)); return low(np.moveaxis(y, 0, 0).T, 5200, 1).T
@sound('pearlwater', 3)
def p_bubbles(): return low(mix(1.5, *[(tone(.12, np.geomspace(f, f * 1.55, n_of(.12))) * shape(.12, .015, .09), i * .085 * between(.8, 1.2), 1 - i * .06) for i, f in enumerate(synth.rng.uniform(370, 1070, 11))]), 3600)
@sound('pearlwater', 3)
def p_whale():
    s = between(3, 4.2); a = between(150, 230); f = curve(s, [(0, a), (s * .3, a * between(1.3, 1.9)), (s * .6, a * between(1.0, 1.3)), (s, a * between(.6, .9))])
    return far(tone(s, f, .012, 5.4, ((1, 1), (2, .35), (3, .12), (4, .05))) * np.sin(np.pi * t_of(s) / s) ** 1.2, 3.4, .65, 1500)
@sound('pearlwater', 2)
def p_swim(): return low(whoosh(1.8, 160, 620, .4, .6), 1500)
@sound('pearlwater', 2)
def p_shell(): return far(mix(.8, *[(struck(.12, between(1300, 1900), ((1, 1, .5), (2.4, .4, .3)), .3), at, g) for at, g in ((0, 1), (.16, .6), (.27, .4))]), 1.6, .5, 4000)

# ---- Corsair's Wake: the deck of a ship under way ----
@place
def corsair():
    s = LONG + OVER; t = np.arange(n_of(s)) / SR; y = air(165, .45, .33) + gusts(500, 1500, .09, .16)
    for side, late in ((-.8, 0), (.8, 2.7)):
        w = np.clip(np.sin(2 * np.pi * t / 6.5 + late + .5 * wander(s, .1)), -1, 1) * .5 + .5
        add(y, swept(s, 420 + 1500 * w ** 2, .75) * (.16 + .84 * w ** 2.2), 0, .30, side)
        add(y, band(noise(s), 2600, 7000) * w ** 4, 0, .035, side)
    scatter(y, lambda: creak(between(.5, 1.1), between(190, 320)), 3.4, (.03, .085)); scatter(y, bubble, .5, (.004, .014)); return y
@sound('corsair', 3)
def s_gull():
    n = int(between(2, 5)); y = np.zeros(n_of(n * .34 + .6)); f0 = between(1150, 1500)
    for i in range(n):
        d = between(.2, .3); f = curve(d, [(0, f0 * .8), (d * .25, f0 * 1.25), (d, f0 * .85)]); add(y, tone(d, f, .02, 28, ((1, 1), (2, .7), (3, .45), (4, .2))) * np.sin(np.pi * t_of(d) / d) ** .7, i * .34, .7 + .3 * (i == 0))
    return far(band(y, 900, 6000), 1.2, .4, 4200)
@sound('corsair', 3)
def s_creak(): return mono_room(mix(1.8, (creak(between(1, 1.7), between(170, 290)), 0, 1), (thud(.2, 90, 60, .03), .5, .3)), .6, .2, 2600)
@sound('corsair', 3)
def s_wave(): return mix(3, (whoosh(2.8, 280, 2100, .32, .8), 0, 1), (high(whoosh(1.9, 2200, 5600, .4, .5), 1500), .6, .25))
@sound('corsair', 2)
def s_sail(): return mono_room(mix(1.2, *[(low(whoosh(.16, 180, 800, .3, .7), 1400), at, g) for at, g in ((0, 1), (.19, .7), (.36, .85), (.6, .4))]), .5, .15, 2200)
@sound('corsair', 1)
def s_bell(): return mono_room(mix(3, *[(bell(1.8, 1180, ((.5, .3, 1), (1, 1, .9), (1.51, .4, .5), (2.05, .5, .5), (3.1, .25, .3)), .001), at, g) for at, g in ((0, .9), (.32, 1))]), 1.2, .25)

# ---- Astral Meridian: the mess of a station that turns slowly ----
@place
def astral():
    s = LONG + OVER; y = air(72, .3, .07, .08) + air(154, .2, .12, .06) + air(430, .25, .06) + air(2600, .5, .013)
    for f, g, p in ((55, .018, 0), (82.6, .022, -.5), (110.3, .026, .5), (165.2, .022, -.7), (220.7, .016, .7), (330.4, .006, -.3)): add(y, tone(s, f, 0, 1, ((1, 1), (2, .2)), .0006) * wander(s, .09, .4, 1), 0, g, p)
    return y
@sound('astral', 4)
def a_beep(): f = [880, 1109, 1319, 1480][int(between(0, 3.99))]; n = int(between(1, 3.9)); return mono_room(mix(.8, *[(bell(.16, f * (1.25 if i == 2 else 1), ((1, 1, 1), (2, .15, .5)), .004, 3), i * .13, .8) for i in range(n)]), .7, .3, 5000)
@sound('astral', 3)
def a_relay(): return far(mix(.5, *[(crack(.012, 1500, 6000), at, g) for at, g in ((0, 1), (.09, .7), (.2, .4))], (thud(.08, 170, 110), 0, .5)), .6, .35, 3200)
@sound('astral', 2)
def a_servo(): s = 1.5; return low(tone(s, curve(s, [(0, 180), (.25, 330), (1.2, 340), (s, 170)]), .004, 21, ((1, 1), (2, .5), (3.02, .4), (5, .2))) * np.sin(np.pi * t_of(s) / s) ** .5, 1500) + .02 * band(noise(s), 1000, 3000)
@sound('astral', 2)
def a_hatch(): return mono_room(mix(1.7, (whoosh(.9, 1500, 4200, .15, .5), 0, .7), (thud(.3, 95, 55, .01), .85, .9), (crack(.03, 400, 2500), .85, .5)), .9, .25, 3200)

# ---- Candlemere Hall: a still room high in a tower, with a fire ----
@place
def candlemere():
    y = flames(.24) + air(125, .5, .20) + gusts(300, 640, .05, .1)
    scatter(y, pop, .55, (.012, .05), .5); scatter(y, snap, 5, (.03, .07), .5)
    at = 0
    for i in range(LONG + OVER): add(y, struck(.07, 1450 if i % 2 else 1240, ((1, 1, .5), (2.6, .4, .3)), .4), i, .011, .45)
    return y
@sound('candlemere', 3)
def h_page(): return mix(.7, (whoosh(.5, 1600, 4800, .55, .5), 0, .7), *[(pop(), between(.1, .45), between(.05, .2)) for _ in range(6)], (low(crack(.06, 400, 2600), 2600), .48, .4))
@sound('candlemere', 2)
def h_quill(): return mix(1.5, *[(high(whoosh(between(.05, .13), 3000, 6500, .5, .3), 2000), i * .13 + between(0, .04), between(.4, 1)) for i in range(10)])
@sound('candlemere', 2)
def h_wings(): return low(mix(1, *[(whoosh(.12, 260, 900, .4, .6), i * .125, .9 - .09 * i) for i in range(7)]), 1800)
@sound('candlemere', 2)
def h_chime(): return far(mix(4.4, *[(bell(2.6, hz(m), ((1, 1, 1), (2, .3, .6), (2.99, .25, .4), (4.2, .1, .3)), .002, 4), i * .5, .7) for i, m in enumerate((79, 75, 77, 70))]), 2.6, .6, 3600)
@sound('candlemere', 2)
def h_spark(): return mono_room(sparkle(1.4, [88, 93, 96, 100, 91], .06, 1), 1.6, .4, 8000)

# ---- The Drowsy Badger: a tap room on a wet evening ----
@place
def badger():
    s = LONG + OVER; y = flames(.22) + air(150, .5, .16)
    for side in (-.7, .7): add(y, band(noise(s), 1500, 6500, 1) * wander(s, .15, .5, 1), 0, .055, side); add(y, low(noise(s), 600) * wander(s, .2, .4, 1), 0, .08, side)
    scatter(y, lambda: low(bubble(), 2600), .09, (.004, .016)); scatter(y, pop, .4, (.012, .06), .5); scatter(y, snap, 4, (.03, .08), .5)
    y += .035 * np.stack([low(murmur(s, 4), 520) for _ in range(2)], 1); return y
@sound('badger', 3)
def b_snap(): return mono_room(mix(.8, (snap(), 0, 1), (snap(), between(.08, .4), .5), (thud(.15, 150, 80), .02, .4)), .5, .2, 3600)
@sound('badger', 3)
def b_mug(): return mono_room(mix(.5, (thud(.12, 210, 120), 0, .9), (struck(.12, between(480, 620), ((1, 1, .5), (2.3, .5, .4), (4, .2, .2)), .5), 0, .6), (crack(.03, 500, 3000), .06, .25)), .5, .2, 3200)
@sound('badger', 2)
def b_chair(): return mono_room(creak(between(.5, .9), between(330, 460), .9), .5, .2, 2800)
@sound('badger', 2)
def b_thunder(): s = 5.5; return low(band(noise(s), 30, 190) * curve(s, [(0, 0), (.4, .7), (.9, .35), (1.5, 1), (2.4, .5), (3.2, .6), (s, 0)]) * wander(s, 7, .4, 1), 230)
@sound('badger', 2)
def b_snore():
    s = 1.7; t = t_of(s); e = np.sin(np.pi * t / s) ** 1.4
    y = band(noise(s), 130, 640) * (.35 + .65 * np.clip(np.sin(2 * np.pi * np.cumsum(24 + 9 * e) / SR), 0, 1) ** 2) * e; add(y, whoosh(.5, 500, 1100, .4, .4), 1.15, .18); return low(y, 900)

def encode(path, y, q):
    raw = path + '.wav'; wavfile.write(raw, SR, (np.clip(y, -1, 1) * 32767).astype(np.int16))
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', raw, '-map_metadata', '-1', '-fflags', '+bitexact', '-flags', '+bitexact', '-c:a', 'libvorbis', '-q:a', str(q), path], check=True); os.remove(raw)
def bed(name):
    synth.seed(sum(map(ord, name))); y = loop(high(B[name]().T, 32).T, OVER); at = os.path.join(OUT, 'places', name); os.makedirs(at, exist_ok=True)
    y *= 10 ** ((-26 - loudness(y)) / 20); pk = np.abs(y).max(); y = np.tanh(y * 1.02) if pk > .9 else y
    encode(os.path.join(at, 'bed.ogg'), y, 2.5); return f'{name}/bed {loudness(y):.1f} peak {pk:.2f}'
def one(key):
    f, takes = S[key]; at = os.path.join(OUT, 'places', key[0]); os.makedirs(at, exist_ok=True)
    for i in range(takes):
        synth.seed(sum(map(ord, key[0] + key[1])) * 17 + i); y = trim(high(f(), 35), .004, .03); y *= .7 / np.abs(y).max()
        encode(os.path.join(at, key[1] + (str(i + 1) if takes > 1 else '') + '.ogg'), y, 4)
    return f'{key[0]}/{key[1]} x{takes} {len(y) / SR:.2f}s {loudness(y):.1f}'
if __name__ == '__main__':
    want = sys.argv[1:] or list(B)
    with Pool() as p:
        for line in p.imap(one, [k for k in S if k[0] in want]): print(line)
        for line in p.imap(bed, [k for k in B if k in want]): print(line)
