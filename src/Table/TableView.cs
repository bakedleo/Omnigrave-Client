using Godot;
using Omnigrave.Arenas;

namespace Omnigrave.Tables;

/// <summary>
/// The table of a duel or a replay inside an arena: cards, piles, both hands, the places on the felt, and all their motion. Give it a
/// <see cref="Laid"/> for each board; it moves what changed. Set <see cref="Layout"/> first, and again when the kind of table changes.
/// </summary>
public partial class TableView : Node3D
{
    public ArenaView Arena { get; }
    public Seat Eye { get; } = new();
    public Effects Effects { get; private set; }
    public TableLayout Layout { get; private set; } = null!;
    public string Back = "";
    /// <summary>0 paper, 1 sleeve, 2 foil.</summary>
    public int Finish = Settings.More.GetValueOrDefault("finish", "paper") switch { "sleeve" => 1, "foil" => 2, _ => 0 };
    /// <summary>Large pictures on the field too.</summary>
    public bool Fine => Settings.Quality >= 2;
    public bool Labels = true;
    /// <summary>The room beside the player's hand that panels leave, in parts of the window's height: how wide the fan may be.</summary>
    public float HandRoom = 1.1f;
    /// <summary>The own hand is only looked at: cards have no lift and no drag.</summary>
    public bool Still;

    /// <summary>A blow of the newest board has yet to land.</summary>
    internal bool Striking => _laid.Blows.Count > 0 && Settings.Motion;
    internal ArrayMesh Sheet = null!;
    internal QuadMesh GlowSheet = null!;
    internal ShaderMaterial GlowLook = null!;
    readonly Dictionary<string, CardNode> _cards = [];
    /// <summary>The own hand from left to right, as the player ordered it.</summary>
    readonly List<CardNode> _hand = [];
    readonly List<CardNode> _far = [];
    readonly List<CardNode> _going = [];
    readonly List<Label3D> _names = [];
    readonly Dictionary<string, MeshInstance3D> _mats = [];
    Laid _laid = new();
    MultiMeshInstance3D _shades = null!, _frames = null!;
    ShaderMaterial _frameLook = null!;
    Tracery _tracery = null!;
    void Trace(bool still) => _tracery.Write([.. _cards.Values.Where(c => c.Berth is not null && c.Piece.Zone != "hand" && c.Piece.Zone != "stone")], _slots, _laid.Names, _names.Where(l => l.Visible).Select(Said), still || Still);
    List<Slot> _slots = [];
    double _t;

    public TableView() : this(null!) { }
    public TableView(ArenaView arena)
    {
        Arena = arena;
        Effects = new(this);
    }

    public override void _Ready()
    {
        Arena.World.AddChild(Eye);
        Eye.TopLevel = true;
        Eye.FarSight = Arena.Data.Info["far"].FOr(120);
        Eye.WholeRoom = !Arena.Data.Mini;
        if (Arena.Data.Mini) Eye.Zoom = .8f;
        Eye.Tilt = _tilt = (float)Settings.Tilt;
        Eye.MakeCurrent();
        _shades = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, SortingOffset = -.5f, MaterialOverride = new ShaderMaterial { Shader = Shaders.File("table/shade") } };
        _frameLook = new() { Shader = Shaders.File("table/slots") };
        _frames = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, SortingOffset = -1, MaterialOverride = _frameLook };
        foreach (var m in new[] { _shades, _frames })
        {
            m.Multimesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One } };
            m.CustomAabb = new(new(-12, -8, -1), new(24, 16, 12));
            AddChild(m);
        }
        AddChild(_tracery = new(this, Arena));
        Ink();
    }

    /// <summary>The colours of the arena's own lines.</summary>
    void Ink()
    {
        _frameLook.SetShaderParameter("soft", Arena.Soft.A(.62f));
        _frameLook.SetShaderParameter("ink", Arena.Line);
        _frameLook.SetShaderParameter("lit", Arena.Lit);
    }

    /// <summary>A phone's form of the table for this shape of the window, or none.</summary>
    public static string Form(Vector2 field) => !App.Touch ? "" : field.X < field.Y ? "tall" : field.Y < 480 ? "low" : "wide";

    public void Use(TableLayout layout)
    {
        Layout = layout;
        Sheet = MakeSheet(layout.Aspect, layout.Radius, layout.Thin);
        const float reach = .16f;
        GlowSheet = new QuadMesh { Size = new(layout.Aspect + 2 * reach, 1 + 2 * reach) };
        GlowLook = new ShaderMaterial { Shader = Shaders.File("table/glow") };
        GlowLook.SetShaderParameter("aspect", layout.Aspect);
        GlowLook.SetShaderParameter("radius", layout.Radius);
        GlowLook.SetShaderParameter("reach", reach);
        Eye.Box = layout.Box;
        foreach (var c in _cards.Values.Concat(_going)) c.QueueFree();
        _cards.Clear(); _hand.Clear(); _far.Clear(); _going.Clear();
        _held = null; _over = null;
        _lines = []; if (_drawn is not null) _drawn.Mesh = null;
        Frames();
    }

    /// <summary>A card one unit high with round corners: front, back and rim.</summary>
    static ArrayMesh MakeSheet(float w, float r, float thin)
    {
        const int steps = 5;
        var rim = new List<Vector2>();
        foreach (var (cx, cy, a0) in new[] { (w / 2 - r, .5f - r, 0f), (-w / 2 + r, .5f - r, 90f), (-w / 2 + r, -.5f + r, 180f), (w / 2 - r, -.5f + r, 270f) })
            for (var i = 0; i <= steps; i++) { var a = Mathf.DegToRad(a0 + 90f * i / steps); rim.Add(new(cx + r * MathF.Cos(a), cy + r * MathF.Sin(a))); }
        var (v, n, uv, part, ix) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<Vector2>(), new List<int>());
        foreach (var (z, side) in new[] { (thin / 2, 0), (-thin / 2, 1) })
        {
            var b = v.Count;
            v.Add(new(0, 0, z)); uv.Add(new(.5f, .5f));
            foreach (var p in rim) { v.Add(new(p.X, p.Y, z)); uv.Add(new(side == 0 ? p.X / w + .5f : .5f - p.X / w, .5f - p.Y)); }
            for (var i = 0; i <= rim.Count; i++) { n.Add(new(0, 0, side == 0 ? 1 : -1)); part.Add(new(side, 0)); }
            // Godot draws the side whose corners run clockwise.
            for (var i = 0; i < rim.Count; i++) { int p = b + 1 + i, q = b + 1 + (i + 1) % rim.Count; ix.AddRange(side == 0 ? [b, q, p] : [b, p, q]); }
        }
        var e = v.Count;
        for (var i = 0; i <= rim.Count; i++)
        {
            var p = rim[i % rim.Count];
            foreach (var z in new[] { thin / 2, -thin / 2 }) { v.Add(new(p.X, p.Y, z)); n.Add(new Vector3(p.X, p.Y, 0).Normalized()); uv.Add(new(0, z / thin + .5f)); part.Add(new(2, 0)); }
        }
        for (var i = 0; i < rim.Count; i++) { var k = e + i * 2; ix.AddRange([k, k + 2, k + 1, k + 2, k + 3, k + 1]); }
        var a_ = new Godot.Collections.Array(); a_.Resize((int)Mesh.ArrayType.Max);
        a_[(int)Mesh.ArrayType.Vertex] = v.ToArray(); a_[(int)Mesh.ArrayType.Normal] = n.ToArray(); a_[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); a_[(int)Mesh.ArrayType.TexUV2] = part.ToArray(); a_[(int)Mesh.ArrayType.Index] = ix.ToArray();
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a_);
        return m;
    }

    // ---- a new board ----
    const float Flight = 320, Far = 140;
    static float Gap(int n) => Math.Clamp(900f / Math.Max(1, n), 28, 130);
    /// <summary>How long this many cards take to their places, at speed 1, in milliseconds.</summary>
    public static float TravelTime(int n) => n == 0 ? 0 : (n - 1) * Gap(n) + Flight + Far;
    public const float PushTime = 280, StrikeTime = 350, TurnTime = 260;
    static bool Moving => Settings.Motion;
    /// <summary>The table's own time in milliseconds. `Frozen` stops it for pictures (see EffectsTry).</summary>
    internal static double Now => Frozen ?? Time.GetTicksUsec() / 1000.0 * Settings.Speed;
    internal static double? Frozen;

    /// <summary>Lays a board. Cards that moved fly, the rest closes up.</summary>
    public void Lay(Laid next)
    {
        // Once the game is over nobody attacks any more.
        if (Over && next.Pieces.Any(p => p.Attacking || p.Defending)) next.Pieces = [.. next.Pieces.Select(p => p with { Attacking = false, Defending = false })];
        var before = _laid;
        _laid = next;
        var berths = Layout.Place(next.Pieces, next.Open);
        var still = next.Fresh || !Moving;
        var made = new Dictionary<string, CardNode>();
        var moves = next.Fresh ? [] : next.Moves.Where(m => _cards.ContainsKey(m.From) && next.Pieces.Any(p => p.Key == m.To)).ToList();
        var pieces = next.Pieces.ToDictionary(p => p.Key);
        bool Pile(Piece p) => Layout.Zones.GetValueOrDefault(p.Zone)?.Pile == true;
        var flying = moves.Count(m => !m.Quiet);
        var i = 0;
        // A blow lands before what falls is carried away.
        double wait = next.Blows.Count > 0 && !still ? StrikeTime : 0;
        var used = new HashSet<string>();
        var ghosts = new List<(Move Move, CardNode Card, double Delay)>();
        foreach (var m in moves.OrderBy(m => m.Quiet))
        {
            var to = pieces[m.To];
            var from = _cards[m.From];
            var delay = m.Quiet || still ? 0 : wait + i++ * Gap(flying);
            if (Pile(to))
            {
                // It flies onto the pile, which shows its old top card until then.
                if (still || m.Quiet) continue;
                CardNode ghost;
                if (!Pile(from.Piece) && used.Add(m.From) && !pieces.ContainsKey(m.From)) { ghost = from; _cards.Remove(m.From); }
                else { ghost = Make(from.Piece with { Count = 1, Title = "", Ready = false }); ghost.Now = Top(from); ghost.Placed = true; }
                ghosts.Add((m, ghost, delay));
                continue;
            }
            if (made.ContainsKey(m.To)) continue;
            CardNode card;
            if (!Pile(from.Piece) && used.Add(m.From)) { card = from; _cards.Remove(m.From); }
            else { card = Make(to with { Down = from.Piece.Down, Title = "" }); card.Now = Top(from); card.Placed = true; }
            made[m.To] = card;
            if (!m.Quiet && !still) Fly(card, delay);
        }
        // What stays under its key.
        foreach (var p in next.Pieces)
        {
            if (made.ContainsKey(p.Key)) continue;
            if (_cards.Remove(p.Key, out var had) && (had.Piece.Zone == p.Zone || Moving))
            {
                made[p.Key] = had;
                if (!still && had.Piece.Zone != p.Zone) Fly(had, wait + i++ * Gap(flying + 1));
            }
            else { had?.QueueFree(); made[p.Key] = Make(p); }
        }
        foreach (var gone in _cards.Values) { if (still || gone.Push == default && wait == 0) gone.QueueFree(); else { _going.Add(gone); gone.Start = Now + wait; gone.Time = 1; gone.Rest = gone.Now; } }
        _cards.Clear();
        foreach (var (key, card) in made)
        {
            var p = pieces[key];
            _cards[key] = card;
            var old = card.Placed ? card.Piece : null;
            // A pile is not turned over as a whole: its top card is another one.
            var turns = old is not null && p.Count <= 1 && old.Count <= 1 && p.Zone != "hand" && old.Zone == p.Zone && (old.Turned != p.Turned || old.Down != p.Down);
            // A card dropped on its place lies there until the game follows.
            var lies = card == _laidDown && card.Berth is not null && p.Zone == "hand" && !next.Fresh;
            if (card == _laidDown && !lies && p.Zone != "hand") _laidDown = null;
            if (!lies) card.Berth = berths.GetValueOrDefault(key);
            if (card.Berth is { } b && !lies) card.Rest = Rest(p, b);
            var landing = ghosts.Where(g => g.Move.To == key).ToList();
            if (landing.Count > 0 && old is not null) { card.Later = p; card.Start = -1; }
            // Only marks have changed while a card is still on its way to this pile.
            else if (card.Later is not null && !still && _going.Any(g => g.Piece.Zone == p.Zone && g.Piece.Side == p.Side)) card.Later = p;
            else { card.Later = null; card.Visible = true; card.Wear(p); }
            if (landing.Count > 0 && old is null) { card.Visible = false; card.Later = p; }
            if (still) { card.Start = -1; card.Push = default; card.PushStart = -1; }
            else if (!card.Flying && turns) Fly(card, wait, TurnTime, .35f);
            else if (!card.Flying && old is not null && card.Berth is not null && (card.Now.At - card.Rest.At).Length() > .02f) Fly(card, wait, 260, .05f);
            if (card.Berth is not null && !card.Placed) { card.Now = card.Rest; card.Placed = true; }
        }
        // The last one onto a pile brings its new look.
        foreach (var (m, ghost, delay) in ghosts)
        {
            var pile = made[m.To];
            ghost.Berth = null;
            var p = pieces[m.To];
            var top = p.Down || p.Image == "" ? ghost.Piece with { Down = p.Down } : ghost.Piece.Image == "" ? p with { Count = 1, Title = "" } : ghost.Piece with { Down = false };
            ghost.Wear(top with { Zone = p.Zone, Ready = false, Picked = false, Hint = false, Steps = [], Marks = [], Note = "", Attacking = false, Defending = false, Side = p.Side });
            ghost.Rest = Top(pile, pile.Rest);
            Fly(ghost, delay);
            _going.Add(ghost);
        }
        Rows(next);
        foreach (var c in _hand.Concat(_far)) if (!c.Placed) { c.Now = Fan(c); c.Placed = true; }
        Strikes(before, next, still);
        Names(next);
        // Numbers keep off everything else that is written in their line.
        foreach (var c in _cards.Values) c.Fit = 1;
        Letter();
        // A row's name makes way for a word at one of its cards: both are written along the row's edge.
        var notes = _cards.Values.Where(c => c.Piece.Zone != "hand").SelectMany(c => c.Said.Skip(c.Piece.Title != "" ? 1 : 0)).ToList();
        for (var k = 0; k < _names.Count; k++)
            if (_names[k].Visible && Layout.Slots.Any(s => s.Row && s.Zone == next.Names[k].Zone) && Said(_names[k]) is var at && notes.Any(n => Math.Abs(n.Y - at.Y) < .24f && Math.Abs(n.X - at.X) < n.Z + at.Z + .2f)) _names[k].Visible = false;
        var said = _cards.Values.Where(c => c.Piece.Zone != "hand").SelectMany(c => c.Said.Take(1).Select(w => ((CardNode? Card, Vector3 At, bool Number))(c, w, c.Piece.Title.Contains(" / ")))).Concat(_names.Where(l => l.Visible).Select(l => ((CardNode? Card, Vector3 At, bool Number))(null, Said(l), false))).ToList();
        foreach (var n in said.Where(n => n.Number))
            // A number gives way to a name all by itself, two numbers share the room.
            n.Card!.Fit = Math.Clamp(said.Where(o => o.Card != n.Card && Math.Abs(o.At.Y - n.At.Y) < .28f)
                .Select(o => (Math.Abs(o.At.X - n.At.X) - .1f - (o.Number ? 0 : o.At.Z)) / (n.At.Z + (o.Number ? o.At.Z : 0) + .001f)).DefaultIfEmpty(1).Min(), .5f, 1);
        Mats(next);
        Lines(next);
        Frames();
        Trace(still);
        if (!next.Fresh)
        {
            // What leaves is meant itself, not what lies in its place now.
            CardNode? Meant(Fx fx) => fx.Key is null ? null : Effects.Leaves(fx) && Gone(fx.Key) is { } gone ? gone : _cards.GetValueOrDefault(fx.Key) ?? Gone(fx.Key);
            CardNode? Gone(string key) => ghosts.FirstOrDefault(g => g.Move.From == key).Card;
            foreach (var fx in next.Effects) Effects.Play(fx, Meant(fx), fx.To is null ? null : _cards.GetValueOrDefault(fx.To));
        }
        // An attack that was open already keeps its line on a table that is new.
        else if (next.Blows.Count == 0 && next.Pieces.FirstOrDefault(p => p.Attacking) is { } by) Effects.Play(new("attack", by.Key, null, by.Side), _cards[by.Key], next.Pieces.FirstOrDefault(p => p.Defending) is { } at ? _cards[at.Key] : null);
        Stir();
    }

    CardNode Make(Piece p) { var c = new CardNode(this); AddChild(c); c.Wear(p); return c; }

    static Pose Rest(Piece p, Berth b)
    {
        var turn = new Quaternion(Vector3.Back, (p.Side < 0 ? MathF.PI : 0) - (p.Turned ? MathF.PI / 2 : 0));
        if (p.Down) turn *= new Quaternion(Vector3.Up, MathF.PI);
        return new(new(b.X, b.Y, b.Z), turn, b.Size);
    }
    // Where a card comes to lie on a pile, or leaves it.
    static Pose Top(CardNode pile, Pose? at = null) { var p = at ?? pile.Now; if (pile.Piece.Zone != "hand") p.At.Z += pile.Thick * p.Size; return p; }

    void Fly(CardNode c, double delay, float time = 0, float arc = -1)
    {
        c.From = c.Now;
        c.Start = Now + delay;
        var way = c.Berth is null && c.Hand ? 6 : (c.Rest.At - c.Now.At).Length();
        c.Time = time > 0 ? time : Flight + Math.Min(Far, way * 16);
        c.Arc = arc >= 0 ? arc : .55f + Math.Min(.9f, way * .09f);
        c.Over_ = 0;
        Vector2 a = new(c.From.At.X, c.From.At.Y), b = new(c.Rest.At.X, c.Rest.At.Y);
        foreach (var o in _cards.Values)
        {
            if (o == c || !o.Visible || o.Berth is null || o.Flying) continue;
            var at = new Vector2(o.Rest.At.X, o.Rest.At.Y);
            var near = Geometry2D.GetClosestPointToSegment(at, a, b);
            if (near.DistanceTo(at) < (o.Rest.Size + Math.Max(c.From.Size, c.Rest.Size)) * .55f) c.Over_ = Math.Max(c.Over_, o.Rest.At.Z + o.Thick * o.Rest.Size + .02f);
        }
    }

    /// <summary>Both hands, in the order they are drawn.</summary>
    void Rows(Laid next)
    {
        foreach (var (row, side) in new[] { (_hand, 1), (_far, -1) })
        {
            var now = next.Pieces.Where(p => p.Zone == "hand" && p.Side == side).Select(p => _cards[p.Key]).ToList();
            if (side < 0 || next.Fresh) { row.Clear(); row.AddRange(now); }
            else { row.RemoveAll(c => !now.Contains(c)); row.AddRange(now.Except(row).Where(c => c.Berth is null).ToList()); }
        }
        if (_held is not null && !_hand.Contains(_held)) _held = null;
        if (_over is not null && !_cards.ContainsValue(_over)) _over = null;
    }
    public IEnumerable<string> HandKeys => _hand.Select(c => c.Key);

    // ---- attacks ----
    void Strikes(Laid before, Laid next, bool still)
    {
        if (still) return;
        foreach (var b in next.Blows)
        {
            if (Find(b.From) is not { } a) continue;
            var t = b.To is null ? null : Find(b.To);
            var (way, hit, _) = Course(a, t);
            var from = a.Push;
            Effects.Windup(a, t, way, hit);
            // Drawn back a little, then forward ever faster.
            Shove(a, from - way * .16f + new Vector3(0, 0, .3f), StrikeTime * .36f, () => Shove(a, way * hit + new Vector3(0, 0, .12f), StrikeTime * .64f, () =>
            {
                Effects.Impact(a, t, way);
                Sound.Play(t is null || a.Piece.Title.Length > 0 && int.TryParse(a.Piece.Title.Split(' ')[0], out var force) && force >= 2500 ? "heavy" : "impact", a.Now.At.X);
                Shake(t is null ? .05f : .03f);
                var struck = (t ?? a).Now.At + (t is null ? way * hit : default);
                Arena.Stir(struck.X, struck.Y, t is null ? 1 : .8f);
                if (t is not null) Shove(t, way * .16f, 80, () => Shove(t, default, 300));
                Shove(a, way * (hit - .1f) + new Vector3(0, 0, .06f), 70, () => Shove(a, default, 400));
            }, true));
        }
        foreach (var p in next.Pieces.Where(p => p.Attacking))
        {
            var a = _cards[p.Key];
            if (next.Blows.Any(b => b.From == p.Key)) continue;
            var target = next.Pieces.FirstOrDefault(d => d.Defending);
            var (way, _, waits) = Course(a, target is null ? null : _cards[target.Key]);
            Shove(a, way * waits + new Vector3(0, 0, .12f), PushTime);
        }
        // Also one still on its way to where it would have waited.
        foreach (var c in _cards.Values) if (!c.Piece.Attacking && (c.PushStart < 0 ? c.Push : c.PushThen is null ? c.PushTo : default) != default) Shove(c, default, 400);
    }
    /// <summary>The cards on the table in a few words, for the tools: how many lie in each zone, and a number that is the same only for the same table.</summary>
    internal string Told()
    {
        uint sum = 17;
        foreach (var c in string.Join("|", _laid.Pieces.Select(p => $"{p.Key} {p.Zone} {p.Side} {p.Slot} {p.Down} {p.Turned} {p.Count} {p.Title}").Order(StringComparer.Ordinal))) sum = sum * 31 + c;
        return string.Join(" ", _laid.Pieces.GroupBy(p => $"{p.Zone}{(p.Side > 0 ? "+" : "-")}").OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key}{g.Sum(p => Math.Max(1, p.Count))}")) + $" = {sum:x}";
    }
    /// <summary>How far left or right a card lies, for its sounds.</summary>
    public float Across(string key) => Find(key)?.Now.At.X ?? 0;
    CardNode? Find(string key) => _cards.GetValueOrDefault(key) ?? _going.FirstOrDefault(g => g.Key == key);

    (Vector3 Way, float Hit, float Wait) Course(CardNode a, CardNode? t)
    {
        // One that is about to leave is still met where it lies.
        static Vector3 Where(CardNode c) => c.Flying ? c.Now.At : c.Rest.At;
        var from = Where(a);
        var to = t is not null ? Where(t) : new Vector3(from.X * .4f, a.Piece.Side * 3.5f, 0);
        var d = new Vector3(to.X - from.X, to.Y - from.Y, 0);
        float way = Math.Max(.01f, d.Length()), hit = t is null ? way : Math.Max(.25f, way - a.Rest.Size * .82f);
        return (d / way, hit, Math.Min(hit * .6f, .26f + way * .07f));
    }

    static void Shove(CardNode c, Vector3 to, float time, Action? then = null, bool _ = false) { c.PushFrom = c.Push; c.PushTo = to; c.PushTime = time; c.PushStart = Now; c.PushThen = then; }

    // ---- names, places, pictures on the cloth ----
    internal Label3D Words(CardNode c, bool pile, float tall = .185f)
    {
        var l = Ink3D(c.Piece.Engraved || pile ? Pen : tall, pile);
        c.AddChild(l);
        return l;
    }

    Label3D Ink3D(float tall, bool engraved)
    {
        const int px = 56;
        return new Label3D
        {
            Font = Look.Pen(Arena.Data.Id), FontSize = px, PixelSize = tall / px * 1.36f, Uppercase = engraved, Shaded = false, DoubleSided = false,
            Modulate = engraved ? Arena.Number.A(.92f) : Arena.Number.Lightened(.45f), OutlineSize = engraved ? 7 : 12, OutlineModulate = new(0, 0, 0, engraved ? .4f : .7f),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, SortingOffset = engraved ? -.2f : .3f,
        };
    }

    /// <summary>The room a zone's name takes: its middle and half its width.</summary>
    static Vector3 Said(Label3D l) => new(l.Position.X, l.Position.Y, l.Font.GetStringSize(l.Text.ToUpperInvariant(), fontSize: l.FontSize).X * l.PixelSize * l.Scale.X / 2);

    /// <summary>How tall the names of all places are, and how much larger a small screen needs them.</summary>
    const float Pen = .122f;
    float Penned => Eye.Box is { } box ? Math.Clamp(7 / (Eye.Open.Size.X * GetViewport().GetVisibleRect().Size.X / (2 * box.X)) / Pen, 1, 1.4f) : 1;

    /// <summary>The nearest place across the table where words of this half width show whole on a phone.</summary>
    internal float Inside(float x, float half) => Eye.Box is { } box && box.X - half - .06f is > 0 and var most ? Math.Clamp(x, -most, most) : x;

    /// <summary>One size for every name: where two stand too close, or one runs into the next place, all are a little smaller.</summary>
    void Letter()
    {
        var cards = _cards.Values.Where(c => c.Cut && c.Piece.Title != "").ToList();
        foreach (var c in cards) c.Fit = Penned;
        var names = _names.Where(l => l.Visible).ToList();
        var all = cards.SelectMany(c => c.Said.Take(1)).Concat(names.Select(Said)).ToList();
        float fit = 1;
        for (var i = 0; i < all.Count; i++)
        {
            for (var j = i + 1; j < all.Count; j++)
                if (Math.Abs(all[i].Y - all[j].Y) < .16f) fit = Math.Min(fit, (Math.Abs(all[i].X - all[j].X) - .14f) / (all[i].Z + all[j].Z + .001f));
            foreach (var s in Layout.Slots)
                if (!s.Row && Math.Abs(s.Y - all[i].Y) < s.H / 2 + .02f && Math.Abs(s.X - all[i].X) > s.W / 2) fit = Math.Min(fit, (Math.Abs(s.X - all[i].X) - s.W / 2 - .07f) / (all[i].Z + .001f));
        }
        fit = Math.Clamp(fit, .7f, 1);
        if (fit == 1) return;
        foreach (var c in cards) c.Fit *= fit;
        foreach (var l in names) l.Scale *= fit;
    }

    void Names(Laid next)
    {
        var words = Labels ? next.Names : [];
        while (_names.Count < words.Count) { var l = Ink3D(Pen, true); l.Modulate = Arena.Number.A(.8f); AddChild(l); _names.Add(l); }
        for (var i = 0; i < _names.Count; i++)
        {
            var l = _names[i];
            l.Visible = i < words.Count && Spot(words[i]) is not null;
            if (!l.Visible) continue;
            l.Text = words[i].Text;
            l.Scale = Vector3.One * Penned;
            l.Position = Spot(words[i])!.Value;
            l.Position = l.Position with { X = Inside(l.Position.X, Said(l).Z) };
        }
        Vector3? Spot(ZoneName n)
        {
            var s = Layout.Slots.FirstOrDefault(s => s.Zone == n.Zone && (s.Row ? s.Side == n.Side : s.Index == n.Index && (s.Side == n.Side || s.Side == 0)));
            if (s is null) return null;
            if (s.Row) return new(s.X + n.Side * (n.Text.Length * .062f * Penned + .12f - s.W / 2), s.Y + n.Side * (s.H / 2 - .17f), .004f);
            return new(s.X, s.Y + (s.Above ? n.Side : -n.Side) * (s.H / 2 + .16f), .004f);
        }
    }

    async void Mats(Laid next)
    {
        var want = Settings.FieldArt ? next.Mats.ToDictionary(m => m.Image + (next.Mats.Count > 1 ? m.Side : 0)) : [];
        foreach (var (key, had) in _mats.ToList()) if (!want.ContainsKey(key)) { _mats.Remove(key); var gone = CreateTween(); var look = (ShaderMaterial)had.MaterialOverride; gone.TweenMethod(Callable.From<float>(v => look.SetShaderParameter("shown", v)), 1f, 0f, .5); gone.TweenCallback(Callable.From(had.QueueFree)); }
        foreach (var (key, m) in want)
        {
            if (_mats.ContainsKey(key)) continue;
            var both = next.Mats.Count > 1;
            var size = new Vector2(15.4f, both ? 4.9f : 9.4f);
            var look = new ShaderMaterial { Shader = Shaders.File("table/mat"), RenderPriority = -10 };
            var node = new MeshInstance3D { Mesh = new QuadMesh { Size = size }, MaterialOverride = look, Position = new(0, both ? -m.Side * 2.3f : 0, .0012f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, SortingOffset = -2 };
            _mats[key] = node;
            AddChild(node);
            // The part shown keeps the picture's own proportions.
            var c = m.Crop;
            float is_ = c.Size.X / c.Size.Y * Layout.Aspect, should = size.X / size.Y;
            if (is_ < should) { var h = c.Size.Y * is_ / should; c = new(c.Position.X, c.Position.Y + (c.Size.Y - h) * .4f, c.Size.X, h); } else { var w = c.Size.X * should / is_; c = new(c.Position.X + (c.Size.X - w) / 2, c.Position.Y, w, c.Size.Y); }
            look.SetShaderParameter("crop", new Vector4(c.Position.X, c.Position.Y, c.Size.X, c.Size.Y));
            look.SetShaderParameter("size", size);
            look.SetShaderParameter("half_side", both ? (float)m.Side : 0f);
            if (await Art.Get(m.Image) is not { } t || !IsInstanceValid(node)) continue;
            look.SetShaderParameter("picture", t);
            CreateTween().TweenMethod(Callable.From<float>(v => look.SetShaderParameter("shown", v)), 0f, 1f, .8);
        }
    }

    void Frames()
    {
        if (!IsInsideTree() && _frames is null) return;
        _slots = [.. Layout.Slots, .. Layout.Gaps(_laid.Pieces, _laid.Open)];
        _gap = _aim is { Gap: true } a && !_slots.Contains(a);
        if (_gap) _slots.Add(_aim!);
        var m = _frames.Multimesh;
        m.InstanceCount = _slots.Count;
        for (var i = 0; i < _slots.Count; i++)
        {
            var s = _slots[i];
            var (w, h) = Drawn(s);
            m.SetInstanceTransform(i, new Transform3D(Basis.FromScale(new(w + .3f, h + .3f, 1)), new(s.X, s.Y, .002f)));
            m.SetInstanceCustomData(i, new(w, h, State(s), s.Row ? 2 : s.Mark ? 1 : 0));
        }
    }
    // The outline of a whole row stands clear of the next one and of the line across the middle.
    internal static (float W, float H) Drawn(Slot s) => s.Row ? (s.W - .1f, s.H - .16f) : (s.W, s.H);
    Slot? _aim;
    float State(Slot s)
    {
        var spots = _held is not null && Drops is { } d ? d.GetValueOrDefault(_held.Key) ?? [] : _laid.Open;
        // A row that a dragged card may go into lights up as a whole.
        if (s.Row && _held is not null) return spots.Any(o => o.Zone == s.Zone && o.Side == s.Side && o.On is null) ? 1 : 0;
        return s == _aim ? 2 : spots.Any(s.Is) ? 1 : 0;
    }
    /// <summary>The place in a flow row that the dragged card would take is drawn too.</summary>
    bool _gap;
    void Lit() { if (_aim is { Gap: true } a && !_slots.Contains(a) || _gap && _aim is not { Gap: true }) { Frames(); return; } for (var i = 0; i < _slots.Count; i++) { var s = _slots[i]; var (w, h) = Drawn(s); _frames.Multimesh.SetInstanceCustomData(i, new(w, h, State(s), s.Row ? 2 : s.Mark ? 1 : 0)); } }

    // ---- each frame ----
    static float Ease(float k) => k * k * (3 - 2 * k);
    int _stir = 3;
    /// <summary>Something moves: shadows are laid again.</summary>
    void Stir() => _stir = 3;

    public override void _Process(double delta)
    {
        if (Layout is null) return;
        _t += delta;
        var now = Now;
        LookAround((float)delta);
        var hands = _hand.Count + _far.Count > 0;
        foreach (var c in _cards.Values) Step(c, now, (float)delta);
        for (var i = _going.Count - 1; i >= 0; i--)
        {
            var g = _going[i];
            Step(g, now, (float)delta);
            if (g.Flying || g.PushStart >= 0) continue;
            _going.RemoveAt(i);
            if (g.Berth is null) Sound.Play("stack", g.Now.At.X, .6f);
            // It lies on its pile now.
            if (_cards.Values.FirstOrDefault(c => c.Later is not null && (c.Rest.At - g.Rest.At).Length() < .8f && c.Piece.Zone == g.Piece.Zone && c.Piece.Side == g.Piece.Side) is { } pile)
            {
                if (_going.Any(o => o.Piece.Zone == g.Piece.Zone && o.Piece.Side == g.Piece.Side && o.Flying)) { var one = pile.Later!; pile.Wear(g.Piece with { Count = Math.Max(1, one.Count - 1), Title = pile.Piece.Title, Key = one.Key }); }
                else { pile.Wear(pile.Later!); pile.Later = null; }
                pile.Visible = true;
                pile.Now = pile.Rest;
                pile.Pose_();
            }
            g.QueueFree();
            _stir = 2;
        }
        Draws();
        if (_tracery.Tick(_cards.Values)) Trace(false);
        Effects.Tick((float)delta);
        if (_stir > 0 || _held is not null) { _stir--; Shades(); }
    }

    /// <summary>For tests: how deep a card in flight went into the table or a card that lies on it. Null: nobody measures.</summary>
    public (float Depth, string What)? Deepest;
    public int Measured;
    void Measure(CardNode c)
    {
        Measured++;
        var (deep, what) = (c.Under(0), "table");
        foreach (var o in _cards.Values)
            if (o != c && o.Visible && !o.Flying && o.Berth is not null && Math.Abs(o.Now.At.X - c.Now.At.X) < (o.Now.Size + c.Now.Size) * .36f && Math.Abs(o.Now.At.Y - c.Now.At.Y) < (o.Now.Size + c.Now.Size) * .45f
                && (o.Now.At - c.Rest.At).Length() > .4f && (o.Now.At - c.From.At).Length() > .4f && c.Under(o.Now.At.Z + o.Thick * o.Now.Size) is var d && d > deep) (deep, what) = (d, o.Piece.Zone);
        if (deep > Deepest!.Value.Depth) Deepest = (deep, $"{c.Piece.Zone} {c.Piece.Name} over {what}, size {c.Now.Size:0.00}, arc {c.Arc:0.00}, from {c.From.At.Z:0.00} to {c.Rest.At.Z:0.00}");
    }

    void Step(CardNode c, double now, float delta)
    {
        var hand = c.Hand && c.Berth is null && !_going.Contains(c);
        if (hand) c.Rest = Fan(c, delta);
        if (c.Flying)
        {
            var k = (float)((now - c.Start) / c.Time);
            if (k < 0) k = 0;
            else if (k >= 1) { c.Start = -1; c.Now = c.Rest; if (!hand) { Effects.Landed(c); Arena.Stir(c.Rest.At.X, c.Rest.At.Y, .3f); } k = 1; }
            if (c.Flying)
            {
                var e = Ease(k);
                c.Now = c.Way(e);
                if (Deepest is not null) Measure(c);
            }
            _stir = 2;
        }
        else if (hand || (c.Now.At - c.Rest.At).LengthSquared() > 1e-7f || c.Now.Turn != c.Rest.Turn) { c.Now = c.Rest; if (!hand) _stir = 2; }
        if (c.PushStart >= 0)
        {
            var k = (float)((now - c.PushStart) / c.PushTime);
            var e = c.PushThen is null ? Ease(Math.Min(k, 1)) : Math.Min(k, 1) * Math.Min(k, 1);
            c.Push = c.PushFrom.Lerp(c.PushTo, e);
            if (k >= 1) { c.Push = c.PushTo; c.PushStart = -1; var then = c.PushThen; c.PushThen = null; then?.Invoke(); }
            _stir = 2;
        }
        c.Pose_();
    }

    void Shades()
    {
        var all = _cards.Values.Concat(_going).Where(c => c.Visible && !(c.Hand && !c.Flying)).ToList();
        var m = _shades.Multimesh;
        if (m.InstanceCount < all.Count) m.InstanceCount = all.Count + 24;
        m.VisibleInstanceCount = all.Count;
        for (var i = 0; i < all.Count; i++)
        {
            var c = all[i];
            var at = c.Now.At + c.Push;
            float high = Math.Max(0, at.Z), blur = .10f + high * .35f + c.Thick * .4f, strong = Math.Clamp(.62f - high * .16f, 0, 1) * (1 - c.Faint);
            var x = c.Now.Turn * Vector3.Right;
            var flat = new Quaternion(Vector3.Back, MathF.Atan2(x.Y, x.X));
            float w = c.Now.Size * Layout.Aspect / 2, h = c.Now.Size / 2;
            m.SetInstanceTransform(i, new Transform3D(new Basis(flat).Scaled(Vector3.One) * Basis.FromScale(new(2 * (w + blur), 2 * (h + blur), 1)), new(at.X + .02f + high * .12f, at.Y - .035f - high * .16f, Math.Min(.0032f + .012f * (c.Berth?.Under == false && c.Berth.Z > .01f ? 1 : 0), at.Z))));
            m.SetInstanceCustomData(i, new(w, h, blur, strong));
        }
    }

    // ---- hands ----
    /// <summary>Where a hand card is held. The own hand hangs in front of the eye, so it is asked each frame.</summary>
    Pose Fan(CardNode c, float delta = 0)
    {
        var row = c.Piece.Side > 0 ? _hand : _far;
        int n = Math.Max(1, row.Count), i = Math.Max(0, row.IndexOf(c));
        var k = delta <= 0 || c.FanAt < 0 || !Moving ? 1 : 1 - MathF.Exp(-delta * 14);
        var wanted = _held == c ? _heldAt : i;
        c.FanAt = c.FanAt < 0 ? wanted : Mathf.Lerp(c.FanAt, wanted, _held == c ? 1 : k);
        c.FanOf = c.FanOf <= 0 ? n : Mathf.Lerp(c.FanOf, n, k);
        var up = c.Piece.Side > 0 && (c == _over && !Still || c.Piece.Picked || c == _held);
        c.Lift = Mathf.Lerp(c.Lift, up ? 1 : 0, delta <= 0 ? 1 : 1 - MathF.Exp(-delta * 18));
        return c.Piece.Side > 0 ? Own(c, i) : Theirs(c, i, n);
    }

    Pose Own(CardNode c, int i)
    {
        var view = GetViewport().GetVisibleRect().Size;
        var open = new Rect2(Eye.Open.Position * view, Eye.Open.Size * view);
        // In parts of the table's height on the screen: a card's height, the distance to the next, its middle over the lower edge.
        float tilt = Eye.Tilt, scale = Math.Clamp(HandRoom / .38f, .001f, 1) * (Eye.Box is not null ? HandScale : 1), tall = (.128f + tilt * .028f) * scale;
        if (HandClear) tall = Math.Min(tall, Math.Max(tall * .76f, Below(open)));
        var j = c.FanAt - (c.FanOf - 1) / 2;
        var step = Math.Min(.117f * scale, Math.Max(.02f, HandRoom - tall * 1.14f) / Math.Max(1, c.FanOf - 1));
        var high = tall * (1 + .205f * c.Lift);
        float x = j * step, y = Math.Max(-.792f - .0011f * j * j + .102f * c.Lift, -.958f + high * 1.1f);
        if (Eye.Box is not null) y = -1 + high * (1.08f + .1f * c.Lift) + HandUp * 2;
        if (_held == c && _loose is { } free) { x = (free.X - open.GetCenter().X) / open.Size.Y; y = -(free.Y - open.GetCenter().Y) / open.Size.Y * 2; }
        // While the player looks around, the hand is lowered out of sight.
        y -= 1.1f * Ease(Eye.Room);
        var on = open.GetCenter() + new Vector2(x, -y / 2) * open.Size.Y;
        var depth = Eye.Hand - i * .012f - c.Lift * .6f;
        // Godot's ProjectPosition leaves out the offset of a frustum camera.
        float half = Eye.Size / 2, nx = on.X / view.X * 2 - 1, ny = 1 - on.Y / view.Y * 2;
        var at = Eye.GlobalTransform * (new Vector3(Eye.FrustumOffset.X + nx * half * view.X / view.Y, Eye.FrustumOffset.Y + ny * half, -Eye.Near) * (depth / Eye.Near));
        // How high a whole view is at that depth.
        var size = Eye.Size * depth / Eye.Near * (open.Size.Y / view.Y) * high;
        var into = Arena.World.GlobalTransform.AffineInverse();
        var roll = -.04f * j * Math.Min(1, 7 / c.FanOf) * (1 - c.Lift);
        var turn = (into.Basis * Eye.GlobalTransform.Basis).GetRotationQuaternion() * new Quaternion(Vector3.Back, roll);
        if (c.Piece.Down) turn *= new Quaternion(Vector3.Up, MathF.PI);
        return new(into * at, turn, size);
    }
    /// <summary>The hand gets smaller where it would cover the lowest zones and their names.</summary>
    public bool HandClear;
    float _below = 1;
    // The room under them, in parts of the table's height. Closer in or moved, the hand stays as it was.
    float Below(Rect2 open)
    {
        if (_zoom > 1.02f || _pan != default || open.Size.Y < 1) return _below;
        var low = 0f;
        foreach (var s in Layout.Slots) low = Math.Min(low, s.Y - s.H / 2);
        return _below = (open.End.Y - Eye.OnScreen(new(0, low - .34f, 0)).Y) / open.Size.Y / 1.06f;
    }
    /// <summary>On a phone: how large the hand is, and how far over the lower edge.</summary>
    public float HandScale = 1.25f, HandUp;

    // The other player's cards, held up behind the far edge of the table, their backs to the viewer.
    Pose Theirs(CardNode c, int i, int n)
    {
        float j = c.FanAt - (c.FanOf - 1) / 2, high = Ease(Math.Clamp(1 - Eye.Tilt, 0, 1)), breath = Settings.Calm ? 0 : MathF.Sin((float)_t * 1.34f);
        float tilt = 1.855f - 1.52f * high + .018f * breath, radius = 1.1f + 1.12f * high, spread = -j * Math.Min(.225f, 1.7f / c.FanOf), curve = 1 - 2 * high;
        float x = -radius * 1.35f * MathF.Sin(spread), h = 1.1f * (MathF.Cos(spread) - 1) * curve, depth = (i - (n - 1)) * .02f + .2f;
        var at = new Vector3(x, 5.23f - .19f * high + h * MathF.Cos(tilt) - depth * MathF.Sin(tilt), 1.18f - .56f * high + h * MathF.Sin(tilt) + depth * MathF.Cos(tilt) + .017f * breath);
        if (Eye.Box is { } box) at = new(j * Math.Min(.62f, box.X * 1.1f / Math.Max(1, c.FanOf)), box.Y - .1f, .3f + i * .012f);
        var turn = new Quaternion(Vector3.Right, Eye.Box is null ? tilt : 0) * new Quaternion(Vector3.Back, spread * curve * (1 - .32f * high)) * new Quaternion(Vector3.Up, Eye.Box is null ? .05f : 0);
        if (c.Piece.Down) turn *= new Quaternion(Vector3.Up, MathF.PI);
        return new(at, turn, Layout.Size * .97f);
    }

    // ---- for the screen round it ----
    /// <summary>Where a card shows in the window. Null when it isn't drawn.</summary>
    public Rect2? Anchor(string key)
    {
        if (!_cards.TryGetValue(key, out var c)) return null;
        var q = Corners(c.Rest.Size > 0 ? c.Rest : c.Now);
        var r = new Rect2(q[0], Vector2.Zero);
        foreach (var p in q) r = r.Expand(p);
        return r;
    }
    /// <summary>The cards that can be used now, for scripts that play.</summary>
    public IEnumerable<string> ReadyKeys => _cards.Values.Where(c => c.Piece.Ready).Select(c => c.Key);
    /// <summary>Where a place shows in the window.</summary>
    public Vector2? WhereOnScreen(Spot s) => s.On is { } key ? Anchor(key)?.GetCenter()
        : (s.Zone == "table" ? Layout.OwnSide : Layout.Slots.FirstOrDefault(x => x.Index >= 0 && x.Is(s)) ?? Layout.Gaps(_laid.Pieces, [s]).FirstOrDefault()) is { } at ? OnScreen(at.X, at.Y) : null;
    public Vector2 OnScreen(float x, float y, float z = 0) => Eye.OnScreen(new(x, y, z));

    Vector2[] Corners(Pose p)
    {
        float w = Layout.Aspect / 2 * p.Size, h = p.Size / 2;
        var b = new Basis(p.Turn);
        return [.. new[] { new Vector3(-w, h, 0), new(w, h, 0), new(w, -h, 0), new(-w, -h, 0) }.Select(v => Eye.OnScreen(p.At + b * v))];
    }

    /// <summary>The table goes. Its pad stands among the panels of the screen, so it has to be taken along; else it holds the table and its whole arena.</summary>
    public override void _ExitTree()
    {
        Effects.Clear();
        if (_pad is not null && IsInstanceValid(_pad)) _pad.QueueFree();
    }
}
