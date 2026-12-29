#!/usr/bin/env python3
"""Writes data/arenas/lanternwick/walls.bin: where walls, steps, barrels, stalls and low branches of the square stand between the ankles and the hats.
One bit for each .05 of ground, row by row from (-14.6, -12); LanternwickWalls.cs keeps whoever walks clear of them. Run it again when the arena's shapes change. Needs numpy."""
import gzip, json, os
import numpy as np

HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'data', 'arenas', 'lanternwick') + '/'
CELL, X0, Y0, W, H, K, LOW, HIGH = .05, -14.6, -12, 584, 460, 1.07, -.72, .28
ASIDE = {'doors', 'door-glass', 'door-light', 'crags', 'sky'}

info = json.load(open(HERE + 'arena.json')); data = gzip.open(HERE + 'scene.bin.gz').read()
solid = np.zeros((H, W), bool)

def mark(x, y):
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    ok = (i >= 0) & (i < W) & (j >= 0) & (j < H); solid[j[ok], i[ok]] = True

def clip(poly):
    for low in (True, False):
        out = []
        for p, q in zip(poly, poly[1:] + poly[:1]):
            f, g = (p[2] - LOW, q[2] - LOW) if low else (HIGH - p[2], HIGH - q[2])
            if f >= 0: out.append(p)
            if (f >= 0) != (g >= 0): out.append(p + (q - p) * (f / (f - g)))
        poly = out
    return poly

def fill(tri):
    poly = clip(list(tri))
    if not poly: return
    p = (np.array(poly)[:, :2] - (X0, Y0)) / CELL; q = np.roll(p, -1, 0)
    for a, b in zip(p, q):
        n = min(2000, int(np.abs(b - a).max() * 1.5) + 1); s = np.linspace(0, 1, n + 1)
        mark(a[0] + (b[0] - a[0]) * s, a[1] + (b[1] - a[1]) * s)
    for row in range(max(0, int(p[:, 1].min())), min(H - 1, int(p[:, 1].max())) + 1):
        y = row + .5; cut = [a[0] + (b[0] - a[0]) * (y - a[1]) / (b[1] - a[1]) for a, b in zip(p, q) if (a[1] >= y) != (b[1] >= y)]
        if cut: solid[row, max(0, int(np.ceil(min(cut) - .5))):max(0, min(W - 1, int(np.floor(max(cut) - .5))) + 1)] = True

for part in info['parts']:
    if part['kind'] not in ('one', 'many') or 'track' in part or part.get('name') in ASIDE: continue
    m = info['meshes'][part['mesh']]; n = m['vertices']
    if 'short' in m: s = m['short']; v = np.array(s['low']) + np.array(s['size']) * np.frombuffer(data, '<u2', n * 4, s['at']).reshape(-1, 4)[:, :3] / 65535
    else: v = np.frombuffer(data, '<f4', n * 3, m['position']).reshape(-1, 3).astype(float)
    ix = np.frombuffer(data, '<u2' if n < 65536 and len(m['index']) < 3 else '<u4', m['index'][1], m['index'][0]).reshape(-1, 3)
    w = np.array(part['world']).reshape(4, 4)
    rows = np.frombuffer(data, '<f4', part['many'][1] * 16, part['many'][0]).reshape(-1, 4, 4).astype(float) if 'many' in part else [np.eye(4)]
    for r in rows:
        at = ((v @ r[:3, :3].T + r[:3, 3]) @ w[:3, :3] + w[3, :3]) / K
        lo, hi = at.min(0), at.max(0)
        if hi[0] < X0 or lo[0] > -X0 or hi[1] < Y0 or lo[1] > Y0 + H * CELL or hi[2] < LOW or lo[2] > HIGH: continue
        t = at[ix]; near = (t[..., 2].max(1) >= LOW) & (t[..., 2].min(1) <= HIGH)
        for tri in t[near]: fill(tri)

open(HERE + 'walls.bin', 'wb').write(np.packbits(solid, bitorder='little').tobytes())
print(f'{solid.mean():.1%} of the ground is taken')
