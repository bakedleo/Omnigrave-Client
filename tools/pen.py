"""Makes the arenas' pen lettering (fonts/pen-*.ttf) from strokes on a 6 by 10 grid. python3 tools/pen.py STROKES.json; needs fonttools and shapely."""
import json, sys
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.pens.basePen import BasePen
from fontTools.svgLib.path import parse_path
from shapely.geometry import LineString, Point
from shapely.ops import unary_union

S = json.load(open(sys.argv[1]))
UNIT, WIDE, STROKE = 72, 1.15, 1.5
SERIF = "BDFHKMNPR"

class Lines(BasePen):
    """Turns a path into lines, a list for each stroke."""
    def __init__(self): super().__init__(None); self.all = []
    def _moveTo(self, p): self.all.append([p])
    def _lineTo(self, p): self.all[-1].append(p)
    def _curveToOne(self, a, b, c):
        o = self.all[-1][-1]
        for i in range(1, 11):
            t = i / 10; u = 1 - t
            self.all[-1].append(tuple(u**3 * o[k] + 3 * u * u * t * a[k] + 3 * u * t * t * b[k] + t**3 * c[k] for k in (0, 1)))
    def _closePath(self): self.all[-1].append(self.all[-1][0])

def strokes_of(path):
    pen = Lines(); parse_path(path, pen)
    return pen.all

def make(name, own, lean, hard):
    shapes = {**S["punctuation"], **S["glyphs"], **S[own]}
    order, cmap, glyphs, widths = [".notdef", "space"], {32: "space", 0xA0: "space"}, {}, {}
    empty = TTGlyphPen(None).glyph()
    glyphs[".notdef"] = glyphs["space"] = empty
    widths[".notdef"] = widths["space"] = (int(5 * UNIT * WIDE), 0)
    def put(p):  # to font units: y up, the foot of a letter on the line
        x, y = p
        return ((x - lean * (y - 5)) * WIDE, 10 - y)
    for c, strokes in shapes.items():
        if len(c) != 1: continue
        parts = [(s, STROKE) for s in strokes_of(strokes)]
        if not hard and c in SERIF: parts += [([[-1, y], [1.4, y]], .95) for y in (0, 10)]
        ink = []
        for s, w in parts:
            pts = [put(p) for p in s]
            pts = [p for i, p in enumerate(pts) if i == 0 or p != pts[i - 1]]
            line = Point(pts[0]) if len(pts) == 1 else LineString(pts)
            ink.append(line.buffer(w / 2, quad_segs=3, join_style="bevel" if hard else "round"))
        area = unary_union(ink).simplify(.02)
        pen = TTGlyphPen(None)
        for poly in getattr(area, "geoms", [area]):
            for ring, way in [(poly.exterior, False), *[(r, True) for r in poly.interiors]]:
                pts = list(ring.coords)[:-1]
                if ring.is_ccw != way: pts.reverse()
                pts = [(round((x + 1.5 * WIDE) * UNIT), round(y * UNIT)) for x, y in pts]
                pen.moveTo(pts[0]); [pen.lineTo(p) for p in pts[1:]]; pen.closePath()
        n = "u%04X" % ord(c)
        order.append(n); glyphs[n] = pen.glyph(); widths[n] = (round(9 * UNIT * WIDE), 0)
        cmap[ord(c)] = n
        if c.lower() != c and len(c.lower()) == 1: cmap[ord(c.lower())] = n
    f = FontBuilder(1000, isTTF=True)
    f.setupGlyphOrder(order); f.setupCharacterMap(cmap); f.setupGlyf(glyphs)
    f.setupHorizontalMetrics({k: (w, glyphs[k].xMin if hasattr(glyphs[k], "xMin") else 0) for k, (w, _) in widths.items()})
    f.setupHorizontalHeader(ascent=900, descent=-180)
    f.setupNameTable({"familyName": "Omnigrave " + name, "styleName": "Regular"}); f.setupOS2(sTypoAscender=900, sTypoDescender=-180, usWinAscent=900, usWinDescent=180); f.setupPost()
    f.save(f"fonts/pen-{name}.ttf")

make("cut", "cut", 0, True)
make("quill", "quill", .056, False)
make("slant", "quill", .135, False)
