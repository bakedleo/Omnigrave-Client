"""Our own quiet pieces for the arenas, written here note by note and played by the instruments of synth.py. python3 tools/sound/music.py [arena ...]"""
import os, sys
from multiprocessing import Pool
from places import encode
from effects import OUT, crack, mix, thud
from synth import *
import synth

DORIAN, MINOR, MAJOR, LYDIAN, PHRYGIAN, FIVE = [0, 2, 3, 5, 7, 9, 10], [0, 2, 3, 5, 7, 8, 10], [0, 2, 4, 5, 7, 9, 11], [0, 2, 4, 6, 7, 9, 11], [0, 1, 3, 5, 7, 8, 10], [0, 3, 5, 7, 10]

class Piece:
    def __init__(self, root, scale, bpm, beats, sway=.012):
        self.root, self.scale, self.beat, self.sway = root, scale, 60 / bpm, sway; self.tape = np.zeros((n_of(beats * self.beat + 5), 2))
    def pitch(self, step): k = len(self.scale); return self.root + 12 * (step // k) + self.scale[step % k]
    def put(self, y, beat, gain=1, p=0): add(self.tape, y, max(0, beat * self.beat + between(0, self.sway)), gain, p)
    def line(self, play, notes, at=0, gain=1, p=0, up=0):
        """notes: 'step/beats' words; '.' is a rest, a '+' or '-' behind a step sharpens or flattens it. Louder in the middle of a line."""
        words = notes.split(); total = sum(float(w.split('/')[1]) for w in words); b = 0
        for w in words:
            s, d = w.split('/'); d = float(d)
            if s != '.':
                bend = s.count('+') - (1 if s.endswith('-') else 0); m = self.pitch(int(s.strip('+').rstrip('-')) + up) + bend
                self.put(play(m, d * self.beat), at + b, gain * (.78 + .22 * np.sin(np.pi * b / total)) * between(.92, 1.05), p)
            b += d
        return at + b
    def chord(self, play, steps, at, beats, gain=1, spread=.5, roll=0):
        for i, s in enumerate(steps): self.put(play(self.pitch(s), beats * self.beat), at + i * roll, gain, spread * (2 * i / max(1, len(steps) - 1) - 1))
    def done(self, wet=.3, seconds=2.2, dark=4200):
        y = room(self.tape, seconds, wet, dark); y = high(y.T, 38).T; k = n_of(3); y[-k:] *= np.cos(np.linspace(0, np.pi / 2, k))[:, None] ** 2; return y

# ---- players: (midi, seconds) -> sound ----
def harp(m, d): return string(min(4, d + 2.2), hz(m), .45, .9975, .28, 5200) * .5
def lute(m, d): return string(min(2.6, d + 1.3), hz(m), .6, .996, .16, 4200) * .55
def bass(m, d): return low(string(min(3, d + .8), hz(m), .35, .997, .3, 1500), 900) * .8
def dulcimer(m, d): return (string(2.2, hz(m), .8, .9965, .12, 6500) + .7 * string(2.2, hz(m) * 1.0022, .8, .9965, .12, 6500)) * .32
def pipe(m, d): return swell(flute(d + .12, hz(m), .07), min(.09, d * .3), min(.16, d * .4)) * .34
def whistle(m, d): return swell(flute(d + .06, hz(m), .045, .004), min(.04, d * .3), min(.09, d * .4)) * .3
def squeeze(m, d): return swell(reed(d + .05, hz(m)), min(.05, d * .3), min(.09, d * .4)) * .34
def fiddle(m, d): return swell(bow(d + .1, hz(m)), min(.11, d * .35), min(.16, d * .4)) * .5
def strings(m, d): return swell(pad(d + 1.4, hz(m), 1150, 6, .006), min(1.3, d * .5), 1.5) * .5
def glow(m, d): return swell(pad(d + 2.4, hz(m), 700, 7, .008), min(2, d * .6), 2.4) * .55
def glass(m, d): return bell(3.2, hz(m), ((1, 1, 1), (2.0, .22, .55), (4.03, .12, .3), (6.8, .04, .15)), .006, 4.4) * .36
def celesta(m, d): return bell(2.2, hz(m), ((1, 1, 1), (3.99, .28, .35), (9.6, .06, .12)), .002, 5) * .4
def wooden(m, d): return struck(1.1, hz(m), ((1, 1, 1), (3.93, .32, .3), (9.2, .08, .12)), .06) * .45
def bowl(m, d): return bell(5.5, hz(m), ((1, 1, 1), (1.003, .7, 1), (2.71, .3, .6), (5.1, .08, .3)), .05, 3.6) * .4
def horn(m, d): return swell(low(tone(d + .4, hz(m), .003, 4.5, [(k, 1 / k ** 1.2) for k in range(1, 11)], .001), 760), min(.35, d * .4), min(.5, d * .4)) * .4
def voices(m, d):
    s = d + 1.6; f = hz(m); y = sum(tone(s, f * between(.996, 1.004), .008, between(4.4, 5.6), [(k, 1 / k) for k in range(1, 14)], .001) for _ in range(5))
    return swell(band(y, 380, 760, 1) + .35 * band(y, 900, 1250, 1), min(1, d * .5), 1.5) * .22
def drum(f=78, soft=.004): return lambda: mix(.55, (thud(.55, f * 1.5, f, soft), 0, .8), (low(crack(.05, 200, 1600), 1200), 0, .12))
def skin(): return mix(.22, (thud(.22, 240, 150), 0, .35), (crack(.05, 500, 2600), 0, .16))

T = {}
def tune(arena):
    def keep(f): T[(arena, 1 + sum(k[0] == arena for k in T))] = f; return f
    return keep

def bars(lines, beats):
    for l in lines: assert abs(sum(float(w.split('/')[1]) for w in l.split()) - beats) < .01, (l, sum(float(w.split('/')[1]) for w in l.split()))

def fit(written, notes, chords, beats, k=7):
    """The chord under each bar: the written one, unless another carries the bar's melody clearly better."""
    if not notes: return written
    out, bar = [], [[] for _ in written]; at = 0
    for w in notes.split():
        step, d = w.split('/'); d = float(d); i = min(len(bar) - 1, int(at // beats))
        if step != '.': bar[i].append((int(step.strip('+')) % k, d * (1.6 if at % beats == 0 else 1)))
        at += d
    def score(c, i):
        inside = {x % k for x in chords[c]}; return sum(d if n in inside else -.9 * d if d >= 1.6 else -.3 * d for n, d in bar[i]) + .7 * (c == written[i]) + (.8 if c == written[i] and i == len(written) - 1 else 0)
    for i in range(len(written)): out.append(max(chords, key=lambda c: score(c, i)))
    return out

# ---- Moonwell Shrine: harp and a wooden flute, five notes, much air ----
def well(notes, order, flute_from):
    p = Piece(50, FIVE, 58, 72, .02)
    chords = {'a': (0, 3, 5, 7), 'b': (-1, 2, 5, 6), 'c': (-2, 1, 3, 6), 'd': (-3, 2, 4, 7)}
    for i, c in enumerate(order):
        at = i * 4; w = chords[c]
        for j, k in enumerate((0, 1, 2, 3, 2, 1) if i % 2 == 0 else (0, 2, 1, 3)): p.put(harp(p.pitch(w[k]), 1), at + j * (.5 if i % 2 == 0 else 1), .5 if j else .75, (-.35, .1, .3, .5)[k])
        if i % 2 == 0: p.chord(glow, w[:3], at, 8, .20)
    at = flute_from
    for line in notes: at = p.line(pipe, line, at, .62, -.15, 5) + 1
    for at in (0, 16, 32, 48, 64): p.put(bowl(62, 5), at, .16, .4)
    return p.done(.42, 3.2, 4200)
@tune('moonwell')
def _(): return well(['3/1.5 4/.5 5/2 4/1 3/1 2/2 ./1', '2/1 3/1 5/1.5 6/.5 5/3 ./2', '7/1.5 6/.5 5/1 3/1 4/2 ./1 3/1 2/.5 1/.5 0/3', '3/2 5/1 4/1 3/1 2/1 0/4'], 'aabbccadaabbcdaaaa', 8)
@tune('moonwell')
def _(): return well(['5/3 4/1 3/3 ./2', '3/.5 4/.5 5/1 7/2 6/1 5/1 3/3 ./1', '2/1 3/1 2/1 0/2 ./2 5/1 6/1 7/2 5/3', '4/1 3/1 2/1 1/1 0/4'], 'aaccbbaaccddbbaaaa', 12)

# ---- Cinder Sanctum: low drums, a horn far down, struck metal ----
def forge(lines, start):
    p = Piece(45, PHRYGIAN, 63, 72, .01); big, small = drum(48, .008), drum(86)
    for bar in range(18):
        at = bar * 4; g = .55 + .2 * np.sin(np.pi * bar / 18)
        p.put(big(), at, g); p.put(big(), at + 2.5, g * .6)
        if bar >= 4:
            for b, v in ((1.5, .3), (3, .4), (3.5, .25)): p.put(small(), at + b, g * v, .3)
        if bar % 4 == 0: p.chord(glow, [(-7, -3, 0), (-4, -2, 0), (-5, -3, 0), (-7, -3, 2)][bar // 4 % 4], at, 16, .36)
        if bar % 2: p.put(bell(1.6, 830, ((1, 1, .7), (1.51, .5, .6), (2.41, .4, .4)), .001) * .1, at + 2, .5, -.6)
    at = start
    for l in lines: at = p.line(horn, l, at, .85, -.1) + 2
    for at, m in ((8, 69), (24, 70), (40, 72), (56, 69)): p.put(bowl(m, 5), at, .15, .5)
    return p.done(.4, 3, 2600)
@tune('cinder')
def _(): return forge(['0/3 1/1 0/2 -1/2', '0/2 2/2 3/3 1/1 0/4', '4/3 3/1 2/2 1/2 0/2 -1/2 0/4', '2/2 1/2 0/4'], 8)
@tune('cinder')
def _(): return forge(['-3/2 0/4 1/1 -1/1', '4/2 5/1 4/1 2/4', '3/1.5 2/.5 1/2 0/2 1/1 -1/1 0/4', '0/2 -2/2 -3/4'], 12)

# ---- Lanternwick Inn: hammered strings and a recorder on the square, a slow waltz ----
def square(tune_a, tune_b, order):
    bars([*tune_a.values(), *tune_b.values()], 12); p = Piece(50, MAJOR, 96, 3 * 4 * len(order), .014); ch = {'I': (0, 2, 4), 'V': (-3, 1, 4), 'IV': (-4, 0, 3), 'vi': (-2, 0, 2), 'ii': (-6, 1, 3)}
    walk = {'a': ('I', 'vi', 'IV', 'V'), 'b': ('IV', 'I', 'ii', 'V'), 'c': ('vi', 'IV', 'V', 'I'), 'n': ('I', 'IV', 'I', 'I')}
    for i, part in enumerate(order):
        notes = tune_a.get(part) if i % 4 < 2 or tune_b.get(part) is None else tune_b[part]
        for j, c in enumerate(fit(walk[part], notes, ch, 3)):
            at = (i * 4 + j) * 3; w = ch[c]; p.put(bass(p.pitch(w[0] - 7), 1), at, .55)
            for b, k in ((1, 1), (2, 2)): p.put(lute(p.pitch(w[k]), .5), at + b, .4, -.4); p.put(lute(p.pitch(w[(k + 1) % 3]), .5), at + b + .03, .3, -.3)
        if notes: p.line(dulcimer if i < len(order) // 2 else pipe, notes, i * 12, .5 if i < len(order) // 2 else .6, .3, 7)
        if notes and i >= len(order) - 3: p.line(dulcimer, notes, i * 12, .26, .5, 7)
    return p.done(.3, 1.8, 4200)
@tune('lanternwick')
def _(): return square({'a': '2/1 4/1 5/1 4/2 2/1 3/1 2/1 0/1 1/3', 'b': '5/2 4/1 2/2 4/1 3/1 2/1 1/1 4/3', 'c': '5/1 4/1 2/1 3/2 0/1 1/1 2/1 1/1 0/3'}, {'a': '7/1.5 6/.5 5/1 4/2 2/1 3/.5 4/.5 5/1 3/1 4/3'}, 'nabacbacn')
@tune('lanternwick')
def _(): return square({'a': '4/2 2/1 0/1 2/1 4/1 5/2 3/1 4/3', 'b': '3/1 5/1 7/1 4/2 2/1 1/1 3/1 2/1 1/3', 'c': '2/1 0/1 2/1 5/2 3/1 4/1 1/1 1/1 0/3'}, {'c': '5/.5 6/.5 7/1 5/1 3/2 5/1 4/1 3/1 1/1 0/3'}, 'naabcabcn')

# ---- Pearlwater Reef: glass and slow light ----
def reef(cells, tops, roots):
    p = Piece(48, LYDIAN, 54, 4 * len(roots), .03)
    for i, r in enumerate(roots):
        at = i * 4; cell = cells[i % len(cells)]
        if i % 2 == 0: p.chord(glow, (r - 7, r - 3, r + 2, r + 4), at, 8, .26, .7)
        for j, s in enumerate(cell):
            if s is not None: p.put(wooden(p.pitch(r + s), 1), at + j * .5, between(.24, .4), .6 * np.sin(j * 1.9 + i))
    at = 8
    for l in tops: at = p.line(glass, l, at, .62, between(-.4, .4), 14) + 1
    return p.done(.5, 3.6, 3600)
@tune('pearlwater')
def _(): return reef([(0, 4, 7, 9, None, 7, 4, None), (2, None, 6, 9, 11, None, 6, None), (0, 4, None, 8, 7, None, 4, 2)], ['4/2 6/1 5/1 4/3 ./1', '2/1 4/1 8/2 6/2 ./2', '9/1.5 8/.5 6/2 4/1 5/1 2/3 ./1', '1/1 2/1 4/2 3/2 ./1 4/4'], (0, 0, 1, 1, 5, 5, 3, 1, 0, 0, 5, 5, 1, 1, 0, 0))
@tune('pearlwater')
def _(): return reef([(0, None, 4, 8, None, 9, None, 7), (7, 4, None, 2, None, 4, 6, None)], ['8/3 6/1 7/2 4/2 ./1', '4/1 5/1 6/2 9/3 ./1', '8/1 6/1 4/1 2/1 3/3 ./2', '4/2 2/2 0/4'], (3, 3, 0, 0, 4, 4, 1, 1, 3, 3, 5, 5, 1, 1, 0, 0))

# ---- Corsair's Wake: a squeezebox and a fiddle, six to the bar, unhurried ----
def deck(verses, walk, order):
    bars(verses.values(), 24); p = Piece(47, MINOR, 126, 6 * 4 * len(order), .012); ch = {'i': (0, 2, 4), 'VII': (-1, 1, 3), 'VI': (-2, 0, 2), 'v': (-3, -1, 1), 'III': (2, 4, 6), 'iv': (-4, 0, 3)}; beat = drum(70)
    for i, part in enumerate(order):
        for j, c in enumerate(fit(walk[part], verses.get(part), ch, 6)):
            at = (i * 4 + j) * 6; w = ch[c]; p.put(bass(p.pitch(w[0]) - 12, 1.2), at, .6); p.put(bass(p.pitch(w[2]) - 12, 1), at + 3, .4)
            for b in (2, 5): p.chord(lute, w, at + b, .6, .22, .5, .03)
            if i: p.chord(squeeze, w[1:], at, 5.6, .13, .5)
            if i >= 2: p.put(beat(), at, .30); p.put(skin(), at + 3, .22, .2)
        for who, gain, side in (((squeeze, .50, -.25),) if i % 4 < 2 else ((fiddle, .52, .25),)) if part != 'n' else (): p.line(who, verses[part], i * 24, gain, side, 7)
        if i == len(order) - 2 and part != 'n': p.line(squeeze, verses[part], i * 24, .3, -.4, 0)
    return p.done(.24, 1.6, 3800)
@tune('corsair')
def _(): return deck({'a': '0/2 2/1 4/2 4/1 3/2 1/1 -1/3 0/2 2/1 4/1 5/1 4/1 6/2 5/1 4/3', 'b': '7/2 6/1 4/2 4/1 5/2 3/1 1/3 0/1 1/1 2/1 3/2 1/1 0/3 0/2 ./1'}, {'n': ('i', 'i', 'VII', 'i'), 'a': ('i', 'VII', 'i', 'v'), 'b': ('III', 'VII', 'iv', 'i')}, 'nabaabn')
@tune('corsair')
def _(): return deck({'a': '4/3 2/2 0/1 1/2 -1/1 1/3 2/2 3/1 4/2 2/1 1/2 0/1 -1/3', 'b': '4/2 5/1 6/2 4/1 5/2 4/1 2/3 3/1 2/1 1/1 2/2 -1/1 0/3 0/2 ./1'}, {'n': ('i', 'VI', 'VII', 'i'), 'a': ('i', 'VII', 'VI', 'v'), 'b': ('III', 'VI', 'VII', 'i')}, 'naabbabn')

# ---- Astral Meridian: long chords and far, small lights ----
def orbit(chords, steps, top):
    p = Piece(45, LYDIAN, 60, 8 * len(chords), .02)
    for i, w in enumerate(chords):
        p.chord(glow, w, i * 8, 8, .34, .8); p.put(swell(tone(9, hz(p.pitch(w[0]) - 12), 0, 1, ((1, 1), (2, .3))), 2, 3) * .3, i * 8, .5)
        for j in range(8 if i else 0):
            s = steps[(i * 3 + j) % len(steps)]
            if s is not None: 
                for e in range(3): p.put(glass(p.pitch(w[s % len(w)] + 14), 1), i * 8 + j + e * .75, .20 * .42 ** e, (-.7, .7, -.3)[e] * (1 if j % 2 else -1))
    at = 16
    for l in top: at = p.line(lambda m, d: swell(tone(d + 1, hz(m), .004, 4.6, ((1, 1), (2, .18), (3, .05))), min(.5, d * .4), 1.0) * .3, l, at, .55, .1, 14) + 2
    return p.done(.5, 4, 5200)
@tune('astral')
def _(): return orbit([(0, 4, 6, 9), (1, 4, 8, 10), (5, 7, 9, 11), (3, 5, 9, 11), (0, 4, 6, 9), (4, 6, 8, 12), (1, 4, 8, 10), (0, 4, 7, 9)], [0, None, 2, 3, None, 1, 2, None, 3, 0], ['4/4 6/2 5/2', '4/3 2/1 1/4', '8/4 6/2 4/2 5/6', '4/2 2/2 0/6'])
@tune('astral')
def _(): return orbit([(5, 9, 11, 14), (3, 7, 9, 12), (0, 4, 8, 11), (4, 8, 10, 13), (5, 9, 11, 14), (1, 5, 8, 10), (0, 4, 6, 9), (0, 4, 7, 11)], [3, None, None, 1, 2, None, 0, None, 2], ['6/3 5/1 4/4', '7/2 8/2 6/4', '4/2 5/2 2/4 ./2', '3/2 1/2 0/6'])

# ---- Candlemere Hall: celesta, plucked low strings and a soft choir ----
def tower(a, b, order):
    bars([a, b], 12); p = Piece(48, MINOR, 84, 3 * 4 * len(order), .016); ch = {'i': (0, 2, 4), 'V': (-3, -1, 1), 'VI': (-2, 0, 2), 'iv': (-4, 0, 3), 'III': (2, 4, 6), 'VII': (-1, 1, 3)}
    walk = {'n': ('i', 'VI', 'i', 'V'), 'a': ('i', 'VI', 'iv', 'V'), 'b': ('III', 'VII', 'VI', 'V'), 'z': ('iv', 'V', 'i', 'i')}
    for i, part in enumerate(order):
        notes = {'a': a, 'b': b, 'z': '3/1 5/1 4/1 1/1 3/1 2/1 0/3 ./3'}.get(part)
        for j, c in enumerate(fit(walk[part], notes, ch, 3)):
            at = (i * 4 + j) * 3; w = ch[c]
            m = [p.pitch(s) for s in w]
            if c == 'V': m[1] += 1
            p.put(bass(m[0] - 12, 1), at, .6)
            for k in (1, 2): p.put(harp(m[k], .5), at + k, .34, .35)
            if i >= 2: 
                for k, q in enumerate(m): p.put(voices(q + 12, 3 * p.beat), at, .30, (k - 1) * .6)
        if notes: p.line(celesta, notes, i * 12, .52, -.2, 14)
        if notes and i % 3 == 2: p.line(whistle, notes, i * 12, .22, .4, 7)
    return p.done(.38, 2.8, 4600)
@tune('candlemere')
def _(): return tower('4/1 3/1 2/1 5/2 4/1 3/1 2/1 0/1 1/3', '6/1 4/1 6/1 8/2 5/1 4/1 5/1 2/1 1/3', 'nabaabz')
@tune('candlemere')
def _(): return tower('0/1 2/1 4/1 7/1.5 6/.5 5/1 3/2 5/1 4/3', '4/2 6/1 5/1 3/1 1/1 2/1 4/1 5/1 4/3', 'naababz')

# ---- The Drowsy Badger: a lute by the fire ----
def tap(parts, order, dance):
    bars(parts.values(), 12); p = Piece(50, DORIAN, 100, 3 * 4 * len(order), .018); ch = {'i': (0, 4, 7), 'VII': (-1, 3, 6), 'III': (2, 6, 9), 'IV': (-4, 0, 3), 'v': (-3, 1, 4)}
    walk = {'a': ('i', 'VII', 'IV', 'i'), 'b': ('III', 'VII', 'v', 'i'), 'c': ('III', 'IV', 'VII', 'i')}; tapd = drum(92)
    for i, part in enumerate(order):
        for j, c in enumerate(fit(walk[part], parts[part], ch, 3)):
            at = (i * 4 + j) * 3; w = ch[c]; p.put(lute(p.pitch(w[0]) - 12 * (w[0] > 1), 2), at, .62, -.35); p.put(lute(p.pitch(w[1]), 1), at + 1, .3, -.3); p.put(lute(p.pitch(w[2]), 1), at + 2, .26, -.25)
            if dance and i > 1: p.put(tapd(), at, .22, .3); p.put(skin(), at + 2, .12, .3)
        p.line(lute, parts[part], i * 12, .62, -.1, 7)
        if i % 4 == 3: p.line(whistle, parts[part], i * 12, .30, .45, 7)
    return p.done(.2, 1.1, 3200)
@tune('badger')
def _(): return tap({'a': '0/1 2/1 4/1 3/1.5 2/.5 1/1 3/1 2/1 0/1 0/3', 'b': '6/1.5 5/.5 4/1 5/1 3/1 1/1 4/1 3/.5 2/.5 1/1 0/3', 'c': '4/1 5/1 6/1 3/2 5/1 4/1 3/1 1/1 0/3'}, 'aabcabca', False)
@tune('badger')
def _(): return tap({'a': '4/.5 5/.5 4/1 2/1 3/.5 4/.5 3/1 1/1 3/1 0/1 3/1 2/3', 'b': '6/1 4/1 6/1 5/.5 4/.5 3/1 1/1 1/1 2/1 4/1 0/3', 'c': '2/.5 4/.5 6/1 4/1 5/1.5 4/.5 3/1 1/1 3/1 -1/1 0/3'}, 'aabbacbca', True)

def make(key):
    synth.seed(sum(map(ord, key[0])) + key[1]); y = T[key](); y = trim(y, .001, .3); y *= 10 ** ((-23 - loudness(y)) / 20); pk = np.abs(y).max()
    if pk > .95: y = np.tanh(y / pk * 1.1) * .92
    at = os.path.join(OUT, 'music'); os.makedirs(at, exist_ok=True); path = os.path.join(at, f'{key[0]}{key[1]}.ogg'); encode(path, y, 3)
    return f'{key[0]}{key[1]} {len(y) / SR:.0f}s {loudness(y):.1f} peak {pk:.2f} {os.path.getsize(path) // 1024} KB'
if __name__ == '__main__':
    with Pool() as p:
        for line in p.imap(make, [k for k in T if k[0] in (sys.argv[1:] or [k[0]])]): print(line, flush=True)
