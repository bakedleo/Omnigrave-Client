using Godot;

namespace Omnigrave;

/// <summary>What the flat boxes of Godot can't draw: gradients, the gold fold and folded corners. Square corners everywhere.</summary>
static class Brush
{
    public static void Quad(Rid on, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd) =>
        RenderingServer.CanvasItemAddPolygon(on, [a, b, c, d], [ca, cb, cc, cd]);

    public static void Fill(Rid on, Rect2 r, Color c) => RenderingServer.CanvasItemAddRect(on, r, c);

    /// <summary>Colours along a slanted line through the box, as CSS linear-gradient(angle, stops) paints them. Two equal stops make a hard edge.</summary>
    public static void Slant(Rid on, Rect2 r, float degrees, params (Color C, float At)[] stops)
    {
        var a = Mathf.DegToRad(degrees);
        var dir = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
        var half = (Mathf.Abs(r.Size.X * dir.X) + Mathf.Abs(r.Size.Y * dir.Y)) / 2;
        Vector2[] box = [r.Position, new(r.End.X, r.Position.Y), r.End, new(r.Position.X, r.End.Y)];
        var mid = r.GetCenter();
        float Along(Vector2 p) => ((p - mid).Dot(dir) + half) / (2 * half);
        for (var i = 0; i + 1 < stops.Length; i++)
        {
            var (c0, t0) = stops[i];
            var (c1, t1) = stops[i + 1];
            if (t1 <= t0) continue;
            var piece = Clip(Clip([.. box], p => Along(p) - t0), p => t1 - Along(p));
            if (piece.Count < 3) continue;
            RenderingServer.CanvasItemAddPolygon(on, [.. piece], [.. piece.Select(p => c0.Lerp(c1, Mathf.Clamp((Along(p) - t0) / (t1 - t0), 0, 1)))]);
        }
    }

    static List<Vector2> Clip(List<Vector2> poly, Func<Vector2, float> side)
    {
        List<Vector2> res = [];
        for (var i = 0; i < poly.Count; i++)
        {
            Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
            float da = side(a), db = side(b);
            if (da >= 0) res.Add(a);
            if (da > 0 && db < 0 || da < 0 && db > 0) res.Add(a.Lerp(b, da / (da - db)));
        }
        for (var i = res.Count - 1; i >= 0 && res.Count > 0; i--) if (res[i].DistanceSquaredTo(res[(i + 1) % res.Count]) < .0001f) res.RemoveAt(i);
        return res;
    }

    public static void Frame(Rid on, Rect2 r, Color c, float w = 1)
    {
        Fill(on, new(r.Position, new(r.Size.X, w)), c);
        Fill(on, new(r.Position.X, r.End.Y - w, r.Size.X, w), c);
        Fill(on, new(r.Position.X, r.Position.Y + w, w, r.Size.Y - 2 * w), c);
        Fill(on, new(r.End.X - w, r.Position.Y + w, w, r.Size.Y - 2 * w), c);
    }

    /// <summary>The gold corner of what is chosen.</summary>
    public static void Corner(Rid on, Rect2 r, float size, Color c) =>
        RenderingServer.CanvasItemAddPolygon(on, [new(r.End.X - size, r.Position.Y), new(r.End.X, r.Position.Y), new(r.End.X, r.Position.Y + size)], [c, c, c]);

    /// <summary>The mark's own fold: three flat facets, light, plain, turned away.</summary>
    public static void Fold(Rid on, Rect2 r) =>
        Slant(on, r, 112, (Look.GoldHi, 0), (Look.GoldHi, .34f), (Look.Gold, .342f), (Look.Gold, .71f), (Look.GoldLo, .712f), (Look.GoldLo, 1));
}

/// <summary>A panel: light from above, a gold rim on its upper edge.</summary>
public partial class PlateBox : StyleBox
{
    readonly StyleBoxFlat _shadow = new() { DrawCenter = false, ShadowSize = 18, ShadowOffset = new(0, 10) };
    public override void _Draw(Rid on, Rect2 r)
    {
        _shadow.ShadowColor = Colors.Black.A(Look.Light ? .10f : .30f);
        _shadow.Draw(on, r);
        // The shadow lies lower than the panel and is hollow: fill what shows of the hollow.
        Brush.Fill(on, new(r.Position.X, r.End.Y, r.Size.X, _shadow.ShadowOffset.Y), _shadow.ShadowColor);
        Brush.Slant(on, r, 168, (Look.Mix(Look.PlateHi, Look.Pn, .62f), 0), (Look.Pn, .42f), (Look.Mix(Look.Pn, Look.Bg0, .7f), 1));
        Brush.Frame(on, r, Look.Line2.A(.55f));
        Brush.Fill(on, new(r.Position, new(r.Size.X, 1)), Look.GoldHi.A(.26f));
    }
}

/// <summary>Under a panel's title: a gold line that fades to the right.</summary>
public partial class RuleBox : StyleBox
{
    public float Inset = 16;
    public override void _Draw(Rid on, Rect2 r)
    {
        float x = r.Position.X + Inset, y = r.End.Y - 1, w = r.Size.X - 2 * Inset;
        void Part(float a, float b, Color ca, Color cb) { a = Math.Min(a, w); b = Math.Min(b, w); if (b > a) Brush.Quad(on, new(x + a, y), new(x + b, y), new(x + b, y + 1), new(x + a, y + 1), ca, cb, cb, ca); }
        Part(0, 130, Look.Gold.A(.75f), Look.Gold.A(.18f));
        Part(130, 340, Look.Gold.A(.18f), Look.Gold.A(0));
    }
}

/// <summary>The main button.</summary>
public partial class FoldBox : StyleBox
{
    public bool Bright;
    public override void _Draw(Rid on, Rect2 r)
    {
        if (Bright) Brush.Fill(on, r, Look.Gold2); else Brush.Fold(on, r);
        Brush.Frame(on, r, Look.GoldHi);
    }
}

/// <summary>What is chosen among others: a wash of gold, a folded corner and, in lists, a line on the left.</summary>
public partial class ChosenBox : StyleBox
{
    public float Corner = 6, Side;
    public bool Fades;
    public override void _Draw(Rid on, Rect2 r)
    {
        if (Fades) Brush.Quad(on, r.Position, new(r.End.X, r.Position.Y), r.End, new(r.Position.X, r.End.Y), Look.Wash, Look.Wash.A(0), Look.Wash.A(0), Look.Wash);
        else Brush.Fill(on, r, Look.Wash);
        if (Side > 0) Brush.Fill(on, new(r.Position, new(Side, r.Size.Y)), Look.Gold);
        Brush.Corner(on, r, Corner, Look.Gold);
    }
}
