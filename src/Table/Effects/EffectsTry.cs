using System.Globalization;
using Godot;
using Omnigrave.Arenas;

namespace Omnigrave.Tables;

/// <summary>
/// Only for work on the effects: /effects/ARENA with --fx=summon-fire,destroy --at=0,100,250 --out=/tmp/fx- [--tilt=.62 --quality=2 --game=ygo --form=tall].
/// Lays a small board, lets each thing happen and takes a picture at each of these milliseconds of the table's time; --at=clip:1500 takes 30 a second.
/// </summary>
public partial class EffectsTry : Screen
{
    public override Behind Stage => Behind.None;
    public override bool Full => true;
    static string Arg(string name, string other) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith($"--{name}=")) is { } a ? a[(name.Length + 3)..] : other;
    static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    TableView? _table;

    static readonly (string, Color)[] Tints = [("fire", new(1, .46f, .2f)), ("water", new(.36f, .72f, 1)), ("wind", new(.46f, .95f, .58f)), ("earth", new(.78f, .56f, .32f)), ("light", new(1, .93f, .62f)), ("dark", new(.66f, .42f, 1)), ("holy", new(1, .82f, .36f)), ("spell", new(.25f, .9f, .75f)), ("trap", new(1, .4f, .75f))];

    public override async void Build()
    {
        Settings.Motion = Arg("motion", "on") == "on";
        var game = Arg("game", "ygo");
        var quality = int.Parse(Arg("quality", "2"));
        Settings.Quality = quality;
        if (Arg("tilt", "") is { Length: > 0 } tilt) Settings.Tilt = N(tilt);
        var arena = await ArenaView.Open(Parts.ElementAtOrDefault(0) ?? "lanternwick", Arg("size", "") == "mini", quality);
        App.It.AddChild(arena);
        _table = new TableView(arena) { Back = Screens.Games.For(game).CardBack is { } b ? Content.Path(game, b) : "" };
        arena.World.AddChild(_table);
        _table.Use(new TableLayout(await Content.Json(game, "client/skin.json"), Arg("form", "")));
        var pictures = Arg("pictures", "").Split(',', StringSplitOptions.RemoveEmptyEntries);
        Piece Card(string key, string zone, int side, int slot, int look, bool down = false, bool turned = false) => new(key, zone, side)
        {
            Slot = slot, Name = "Card", Down = down, Turned = turned, Title = zone == "monster" ? "2500 / 2000" : "",
            Image = down || pictures.Length == 0 ? "" : $"/content/art/{game}/full/{pictures[look % pictures.Length]}", Small = down || pictures.Length == 0 ? "" : $"/content/art/{game}/small/{pictures[look % pictures.Length]}"
        };
        List<Piece> Board() =>
        [
            Card("a1", "monster", 1, 1, 0), Card("a3", "monster", 1, 3, 1), Card("b2", "monster", -1, 2, 2), Card("b3", "monster", -1, 3, 3, turned: true), Card("s1", "spell", 1, 1, 4), Card("s3", "spell", 1, 3, 5, true), Card("t2", "spell", -1, 2, 6),
            Card("h0", "hand", 1, 0, 7), Card("h1", "hand", 1, 1, 8), Card("h2", "hand", 1, 2, 9), Card("o0", "hand", -1, 0, 0, true), Card("o1", "hand", -1, 1, 0, true),
            Card("g", "grave", 1, 0, 5) with { Count = 6, Title = "GY 6" }, Card("G", "grave", -1, 0, 6) with { Count = 4, Title = "GY 4" }, Card("x", "banished", -1, 0, 2) with { Count = 2, Title = "Banished 2" },
            Card("d", "deck", 1, 0, 0, true) with { Count = 31, Title = "Deck 31" }, Card("D", "deck", -1, 0, 0, true) with { Count = 30, Title = "Deck 30" }, Card("e", "extra", 1, 0, 0, true) with { Count = 12, Title = "Extra 12" }
        ];

        double clock = 1000;
        TableView.Frozen = clock;
        async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        async Task To(double ms)
        {
            RenderingServer.RenderLoopEnabled = false;
            while (clock < ms) { clock = Math.Min(ms, clock + 16); TableView.Frozen = clock; await Frame(); }
        }
        var wait = _table;
        wait.Lay(new Laid { Pieces = Board(), Fresh = true });
        await ToSignal(GetTree().CreateTimer(double.Parse(Arg("wait", "2"), CultureInfo.InvariantCulture)), SceneTreeTimer.SignalName.Timeout);

        Laid What(string kind)
        {
            var now = Board();
            void Off(string key) => now.RemoveAll(p => p.Key == key);
            Piece Of(string key) => now.Find(p => p.Key == key)!;
            void Put(string key, Func<Piece, Piece> change) => now[now.FindIndex(p => p.Key == key)] = change(Of(key));
            var laid = new Laid { Pieces = now };
            var name = kind.Split('-')[0]; var own = kind.Contains('-') ? kind[(kind.IndexOf('-') + 1)..] : "";
            var tint = Tints.FirstOrDefault(t => t.Item1 == own) is { Item1: not null } known ? known.Item2 : (Color?)null;
            switch (name)
            {
                case "summon" or "special" or "extra":
                    Off("h1"); now.Add(Card("a2", "monster", 1, 2, 8));
                    if (name == "extra") { Off("a2"); now.Add(Card("a2", "monster", 1, 2, 8)); laid.Moves.Add(new("e", "a2")); } else laid.Moves.Add(new("h1", "a2"));
                    laid.Effects.Add(new("summon", "a2", null, 1, 0, name == "summon" ? "normal" : name, tint)); break;
                case "xyz": // a monster over two others, upright and turned
                    now.Add(Card("a2", "monster", 1, 2, 8)); now.Add(Card("a2x0", "monster", 1, 2, 3) with { Host = "a2", Title = "" }); now.Add(Card("a2x1", "monster", 1, 2, 4) with { Host = "a2", Title = "" });
                    now.Add(Card("b1", "monster", -1, 1, 8, turned: true)); now.Add(Card("b1x0", "monster", -1, 1, 3, turned: true) with { Host = "b1", Title = "" }); now.Add(Card("b1x1", "monster", -1, 1, 4, turned: true) with { Host = "b1", Title = "" });
                    now.Add(Card("a5", "monster", 1, 5, 0, turned: true) with { Image = "", Small = "", Name = "Sky Striker Ace Token", Title = "0 / 0" }); break;
                case "long": // a chain of five
                    foreach (var (key, link) in new[] { ("s1", 1), ("b2", 2), ("a1", 3), ("t2", 4), ("a3", 5) }) { Put(key, p => p with { Steps = [link] }); laid.Effects.Add(new("activate", key, null, key[0] is 'a' or 's' ? 1 : -1, link, Tint: Tints[link].Item2)); } break;
                case "set": Off("h1"); now.Add(Card("s2", "spell", 1, 2, 8, true)); laid.Moves.Add(new("h1", "s2")); laid.Effects.Add(new("set", "s2", null, 1)); break;
                case "activate": laid.Effects.Add(new("activate", "s1", null, 1, 1, Tint: tint)); Put("s1", p => p with { Steps = [1] }); break;
                case "chain": laid.Effects.Add(new("activate", "t2", null, -1, 1, Tint: Tints[8].Item2)); laid.Effects.Add(new("activate", "a3", null, 1, 2, Tint: tint)); break;
                case "destroy" or "banish" or "send":
                    Off("b2"); laid.Moves.Add(new("b2", name == "banish" ? "x" : "G")); Put(name == "banish" ? "x" : "G", p => p with { Image = Board().Find(c => c.Key == "b2")!.Image, Small = Board().Find(c => c.Key == "b2")!.Small, Count = p.Count + 1 });
                    laid.Effects.Add(new(name, "b2", name == "banish" ? "x" : "G", -1, Tint: tint)); break;
                case "attack": Put("a1", p => p with { Attacking = true }); Put("b2", p => p with { Defending = true }); laid.Effects.Add(new("attack", "a1", "b2", 1, Tint: tint)); break;
                case "open": Put("a1", p => p with { Attacking = true }); Put("b2", p => p with { Defending = true }); laid.Fresh = true; break; // an attack found on a new table
                case "direct": Put("a1", p => p with { Attacking = true }); laid.Effects.Add(new("attack", "a1", null, 1, Tint: tint)); break;
                case "battle":
                    Off("b2"); laid.Moves.Add(new("b2", "G")); laid.Blows.Add(new("a1", "b2")); laid.Effects.AddRange([new("attack", "a1", "b2", 1, Tint: tint), new("destroy", "b2", "G", -1)]); break;
                case "blow": laid.Blows.Add(new("b2", null)); laid.Effects.AddRange([new("attack", "b2", null, -1, Tint: tint), new("damage", null, null, 1, 2500)]); break;
                case "last": laid.Blows.Add(new("a1", null)); laid.Effects.AddRange([new("attack", "a1", null, 1, Tint: tint), new("damage", null, null, -1, 2500), new("finish", Side: -1)]); break;
                case "board": break;
                case "damage" or "heal" or "pay" or "draw" or "turn" or "forge": laid.Effects.Add(new(name, null, null, own == "them" ? -1 : 1, name is "forge" or "draw" ? 1 : 1000)); break;
                case "win" or "lose": laid.Effects.Add(new(name, Side: 1)); break;
                default: laid.Effects.Add(new(name, "a3", null, 1, 1, own, tint)); break;
            }
            return laid;
        }

        var at = Arg("at", "80,200,350,500,700,950");
        var outTo = Arg("out", "/tmp/fx-");
        double spent = 0; int frames = 0, draws = 0;
        foreach (var kind in Arg("fx", "summon").Split(','))
        {
            _table.Effects.Clear();
            _table.Lay(new Laid { Pieces = Board(), Fresh = true });
            await To(clock + 32);
            var from = clock;
            App.Uncover();
            _table.Lay(What(kind));
            IEnumerable<double> times = at.StartsWith("clip:") ? Enumerable.Range(0, (int)(N(at[5..]) * .03f)).Select(i => i / .03) : at.Split(',').Select(s => (double)N(s));
            var n = 0; var (before, had) = (spent, frames);
            foreach (var t in times)
            {
                await To(from + t);
                RenderingServer.RenderLoopEnabled = true;
                var began = Godot.Time.GetTicksUsec();
                for (var i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                spent += (Godot.Time.GetTicksUsec() - began) / 2000.0; frames++;
                draws = Math.Max(draws, (int)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame));
                GetViewport().GetTexture().GetImage().SavePng($"{outTo}{kind}-{n++:000}.png");
            }
            GD.Print($"{kind} {n} pictures, {(spent - before) / Math.Max(1, frames - had):0} ms each");
        }
        GD.Print($"{spent / Math.Max(1, frames):0} ms a picture, at most {draws} draw calls");
        GetTree().Quit();
    }

    // ---- pictures out of a real duel ----
    static readonly string? Film_ = Arg("film", "") is { Length: > 0 } to ? to : null;
    static readonly Dictionary<string, int> Filmed = [];
    /// <summary>With --film=/tmp/duel- every kind of thing that happens in a duel is pictured the first times (--times=2; --only=attack,destroy), three times each. Best with a low Speed.</summary>
    internal static async void Film(TableView table, Fx fx, string about)
    {
        if (Film_ is null || Arg("only", "") is { Length: > 0 } only && !only.Split(',').Contains(fx.Kind)) return;
        var name = fx.Kind + (fx.How == "" ? "" : "-" + fx.How);
        var n = Filmed[name] = Filmed.GetValueOrDefault(name) + 1;
        GD.Print($"fx {name} {fx.Key}>{fx.To} side {fx.Side} amount {fx.Amount} {about}");
        if (n > int.Parse(Arg("times", "2"))) return;
        // One at a time: each stops the clock.
        if (_filming) { Filmed[name]--; return; }
        _filming = true;
        try { await Take(table, name, n); } finally { _filming = false; }
    }
    static bool _filming;
    static async Task Take(TableView table, string name, int n)
    {
        var began = TableView.Now;
        var i = 0;
        foreach (var at in new[] { 230, 440, 620 })
        {
            while (TableView.Now < began + at) { await table.ToSignal(table.GetTree(), SceneTree.SignalName.ProcessFrame); if (!IsInstanceValid(table) || !table.IsInsideTree()) return; }
            // A script that plays by itself leaves the drawing off (Devtools): time stands still, then the picture is drawn in one go.
            var (view, frozen) = (table.GetTree().Root, TableView.Frozen);
            TableView.Frozen = began + at;
            for (var f = 0; f < 2; f++) await table.ToSignal(table.GetTree(), SceneTree.SignalName.ProcessFrame);
            TableView.Frozen = frozen;
            if (!IsInstanceValid(table) || !table.IsInsideTree()) return;
            var off = view.Disable3D;
            view.Disable3D = false;
            for (var f = 0; f < 2; f++) RenderingServer.ForceDraw(false);
            view.GetTexture().GetImage().SavePng($"{Film_}{name}-{n}-{i++}.png");
            view.Disable3D = off;
        }
    }

    public override void _Process(double delta)
    {
        if (_table is null) return;
        var form = Arg("form", "");
        _table.HandRoom = form == "tall" ? Size.X / Size.Y * .97f : 1.1f;
        _table.HandScale = form == "tall" ? 1.42f : form == "low" ? 1.6f : 1;
    }
}
