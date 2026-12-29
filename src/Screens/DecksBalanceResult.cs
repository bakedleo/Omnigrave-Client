using System.Globalization;
using Godot;

namespace Omnigrave.Screens;

/// <summary>What a balance test found: each deck's share, the numbers, the cards and the duels.</summary>
public partial class BalanceResult : VBoxContainer
{
    readonly string _game = "";
    static readonly Dictionary<string, J> Cards = [];
    readonly HashSet<string> _asked = [];
    /// <summary>The name of a deck, 0 or 1.</summary>
    public Func<int, string> Named = _ => "";
    J _d;
    int _deck;
    bool _all;
    string _run = "";

    public BalanceResult() { }
    public BalanceResult(string game) { _game = game; MouseFilter = MouseFilterEnum.Pass; SizeFlagsHorizontal = SizeFlags.ExpandFill; AddThemeConstantOverride("separation", 18); }

    static bool Small => App.It.Size.X < 620;
    static Color Ink(int side) => side == 0 ? Look.Light ? Look.GoldLo : Look.Gold2 : Look.Blue;
    public static string Percent(double share) => $"{(int)Math.Round(share * 100, MidpointRounding.AwayFromZero)}%";
    static string Percent(J side, bool other = false) => side["of"].Int == 0 ? "–" : Percent((other ? side["of"].Num - side["wins"].Num : side["wins"].Num) / side["of"].Num);

    public void Show(J detail, bool chosen)
    {
        _d = detail;
        this.Clear();
        var run = _d["run"];
        if (run.None) { _run = ""; AddChild(Ui.Muted(chosen ? "Loading" : "No Test")); return; }
        if (run["id"].Str != _run) { _run = run["id"].Str; _deck = 0; _all = false; }
        var s = run["stats"];
        var any = s["duels"].Int > 0;

        // ---- who wins ----
        var top = Ui.Row(16);
        for (var i = 0; i < 2; i++)
        {
            var side = i;
            var name = Ui.Button(Named(i), () => Decks(side), "deck", kind: "Ghost");
            name.TooltipText = "Show Deck"; name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; name.ClipText = true;
            name.AddThemeFontOverride("font", Look.Sans(700)); name.AddThemeFontSizeOverride("font_size", Look.Px(15));
            foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "hover_pressed" }) name.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
            foreach (var state in new[] { "font_hover_color", "font_pressed_color", "icon_hover_color", "icon_pressed_color" }) name.AddThemeColorOverride(state, Look.Gold2);
            name.CustomMinimumSize = new(Math.Min(name.GetThemeFont("font").GetStringSize(name.Text, HorizontalAlignment.Left, -1, Look.Px(15)).X + 26, Math.Max(80, (App.It.Size.X - 90) * (App.It.Size.X < 800 ? .45f : .25f))), name.CustomMinimumSize.Y);
            name.SizeFlagsHorizontal = i == 0 ? SizeFlags.ShrinkBegin : SizeFlags.ShrinkEnd;
            var share = Ui.Text(any ? Percent(i == 0 ? s["share"].Num : 1 - s["share"].Num) : "–", Ink(i), Small ? 34 : 38, 800);
            share.HorizontalAlignment = i == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            top.AddChild(Ui.Col(0, name, share).Grow());
        }
        Control Pair(string a, string b) => a == "–" && b == "–" ? Ui.Text("–", null, 13, 700) : Ui.Row(4, Ui.Text(a, Ink(0), 13, 700), Ui.Text("–", null, 13, 700), Ui.Text(b, Ink(1), 13, 700));
        Control Plain(string text, Color? ink = null) => Ui.Text(text, ink, 13, 700);
        var numbers = new PageTiles(Small ? 240 : App.It.Size.X > 1700 ? App.It.Size.X * .17f : 200, 32) { Rows = 6 };
        void Number(string name, Control value) => numbers.AddChild(Ui.Row(12, Ui.Muted(name).Do(l => l.Grow()), value).High(26));
        Number("Range", Plain(any ? $"{(int)Math.Round(s["low"].Num * 100)}–{Percent(s["high"].Num)}" : "–"));
        Number("Duels", Plain($"{run["done"].Int} / {run["duels"].Int}"));
        Number("Wins", Pair(s["winsA"].Int.ToString(), s["winsB"].Int.ToString()));
        Number("Draws", Plain(s["draws"].Int.ToString()));
        // A second one lost by the one was won by the other who went first.
        Number("Going First", Pair(Percent(s["aFirst"]), Percent(s["aSecond"], true)));
        Number("Going Second", Pair(Percent(s["aSecond"]), Percent(s["aFirst"], true)));
        Number("First Player Wins", Plain(Percent(s["first"])));
        Number("Average Length", Plain(any ? $"{s["turns"].Num.ToString("0.#", CultureInfo.InvariantCulture)} turns" : "–"));
        if (s["faults"].Int > 0) Number("Broke Off", Plain(s["faults"].Int.ToString(), Look.Red2));
        AddChild(Ui.Col(10, top, new BalanceBar(any, s["share"].F, s["low"].F, s["high"].F), numbers));

        // ---- the duels that run ----
        if (_d["playing"].Count > 0) AddChild(Part("Playing", Ui.Flow(8, [.. _d["playing"].OrderBy(p => p["number"].Int).Select(p => new BalanceTurn(p["number"].Int + 1, p["turn"].Int))])));

        if (_d["analysis"] is { None: false } a && _d["played"].Count > 0) Analysis(a);
        else if (_d["reading"].Bool) AddChild(Part("Findings", Ui.Muted("Loading")));

        // ---- the duels that are over ----
        if (_d["played"].Count == 0) return;
        var grid = new PageTiles(44, 6);
        foreach (var p in _d["played"].OrderBy(p => p["number"].Int)) grid.AddChild(new BalanceDuel(p, Named, () => Replay(p["number"].Int)));
        AddChild(Part("Replays", grid));
    }

    static Control Part(string title, Control body, Control? right = null) => Ui.Col(9, right is null ? Ui.Caps(title) : Ui.Row(12, Ui.Caps(title).Do(l => l.VerticalAlignment = VerticalAlignment.Center), Ui.Space(), right), body);

    // ---- what stands out ----
    void Analysis(J a)
    {
        Names([.. a["a"]["cards"].Concat(a["b"]["cards"]).Select(c => c["id"].Str)]);
        var lengths = a["lengths"].ToList();
        var found = new PageTiles(Small ? 240 : 330, 6);
        // What is said about one card stands together.
        foreach (var g in a["findings"].GroupBy(f => (Deck: f["deck"].None ? -1 : f["deck"].Int, Card: f["card"].Str)))
        {
            List<string> said = [];
            foreach (var f in g)
            {
                var (x, y) = (Percent(f["share"]), Percent(f["than"]));
                said.Add(f["kind"].Str switch
                {
                    "first" => f["than"]["of"].Int > 0 ? $"Wins {x} going first, {y} going second" : $"The first player wins {x}",
                    "length" => lengths.Count > 1 ? $"Wins {x} up to turn {lengths[0]["to"].Int}, {y} from turn {lengths[^1]["from"].Int}" : $"Wins {x} of short duels, {y} of long ones",
                    "stuck" => $"Left in hand in {x} of duels",
                    _ => $"Wins {x} with it early, {y} without"
                });
            }
            var text = string.Join(" · ", said);
            text = said.Count > 1 ? string.Join(" · ", said.Select((t, i) => i == 0 ? t : char.ToLowerInvariant(t[0]) + t[1..])) : text;
            var name = g.Key.Card != "" ? Known(g.Key.Card)["name"].Or("Card") : g.Key.Deck >= 0 ? Named(g.Key.Deck) : "Going First";
            found.AddChild(new BalanceFound(_game, g.Key.Card == "" ? "" : Known(g.Key.Card)["image"].Str, g.Key.Card != "", name, text, g.Key.Card == "" || g.Key.Deck < 0 ? Look.Line2 : Ink(g.Key.Deck)));
        }
        AddChild(Part("Findings", found.GetChildCount() > 0 ? found : Ui.Muted(_d["reading"].Bool ? "Loading" : a["enough"].Bool ? "None" : "Too Few Duels")));

        if (a["a"]["cards"].Count + a["b"]["cards"].Count > 0)
        {
            var hold = Ui.Col(0);
            var pick = Ui.Choice(new[] { 0, 1 }.Select(i => (i, Short(Named(i)))), _deck, i => { _deck = i; _all = false; Table(hold, a); });
            AddChild(Part("Cards", hold, pick));
            Table(hold, a);
        }

        var ways = new PageTiles(240, 40, even: false, fill: true);
        if (lengths.Count > 0) ways.AddChild(Part("Length", Lines(lengths.Select(l => (l["to"].Int > l["from"].Int ? $"{l["from"].Int}–{l["to"].Int} turns" : l["from"].Int == 1 ? "1 turn" : $"{l["from"].Int} turns", Percent(l["a"]), Percent(l["a"], true))))));
        if (a["ends"].Count > 0) ways.AddChild(Part("Won By", Lines(a["ends"].Select(e => (Words(e["reason"].Str), e["a"].Str, e["b"].Str)))));
        if (ways.GetChildCount() > 0) { ways.Rows = 18; AddChild(ways); }
    }

    static Control Lines(IEnumerable<(string Name, string A, string B)> rows) =>
        Ui.Col(0, [.. rows.Select(r => Ui.Row(4, Ui.Muted(r.Name).Do(l => l.Grow()), Ui.Text(r.A, Ink(0), 13, 700), Ui.Text("–", null, 13, 700), Ui.Text(r.B, Ink(1), 13, 700)).High(28))]);

    static string Short(string name) => name.Length > (Small ? 12 : 24) ? name[..(Small ? 11 : 23)].TrimEnd() + "…" : name;
    static string Words(string reason) => reason switch { "deck" or "deckout" or "deck_out" => "Deck Out", "" => "Other", _ => string.Join(' ', reason.Split('_', '-').Select(w => w == "" ? w : char.ToUpperInvariant(w[0]) + w[1..])) };

    void Table(VBoxContainer hold, J a)
    {
        hold.Clear();
        var cards = a[_deck == 0 ? "a" : "b"]["cards"].ToList();
        var small = Small;
        float W(float w) => Look.Px((int)w);
        Label Cell(string text, float wide, Color? ink = null, int weight = 600) => Ui.Text(text, ink, 13, weight).Do(l => { l.CustomMinimumSize = new(W(wide), 0); l.HorizontalAlignment = HorizontalAlignment.Right; });
        Label Head(string text, float wide) => Ui.Caps(text).Do(l => { l.CustomMinimumSize = new(W(wide), 0); l.HorizontalAlignment = HorizontalAlignment.Right; l.VerticalAlignment = VerticalAlignment.Bottom; if (small) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.AddThemeConstantOverride("line_spacing", -2); } });
        var gap = small ? 8 : 20;
        var (with, dif, left, word) = small ? (44f, 40f, 44f, 54f) : (90f, 100f, 110f, 80f);
        hold.AddChild(Ui.Pad(Ui.Row(gap, Ui.Caps("Card").Do(l => { l.Grow(); l.VerticalAlignment = VerticalAlignment.Bottom; }), Head(small ? "With" : "Wins With", with), small ? null : Head("Without", 80), Head(small ? "Diff" : "Difference", dif), Head(small ? "Left" : "Left in Hand", left), Head("", word)), small ? 0 : 12, 4, small ? 0 : 12, 6));
        foreach (var c in _all ? cards : cards.Take(8))
        {
            var card = Known(c["id"].Str);
            J x = c["with"], y = c["without"];
            double? more = x["of"].Int > 0 && y["of"].Int > 0 ? Math.Round((x["wins"].Num / x["of"].Num - y["wins"].Num / y["of"].Num) * 100, MidpointRounding.AwayFromZero) : null;
            var (say, ink) = c["verdict"].Str switch { "good" => ("Better", Look.Green), "bad" => ("Worse", Look.Red2), _ => ("Unclear", Look.Muted) };
            var row = Ui.Row(gap, (small ? Ui.Lines(card["name"].Or("Card"), null, 13, 600).Do(l => { l.MaxLinesVisible = 2; l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimWordEllipsis; l.VerticalAlignment = VerticalAlignment.Center; }) : Ui.Text(card["name"].Or("Card"), null, 13, 600, true).Grow()),
                Cell(Percent(x), with), small ? null : Cell(Percent(y), 80), Cell(more is { } n ? (n > 0 ? "+" : "") + n.ToString(CultureInfo.InvariantCulture) : "–", dif), Cell(Percent(c["left"]), left, c["stuck"].Bool ? Look.Red2 : null), Cell(say, word, ink, 700));
            hold.AddChild(Ui.Line());
            var item = Ui.Item(Ui.Pad(row, small ? -12 : 0, 0), () => { if (card["image"].Str is { Length: > 0 } key) CardUi.Zoom(_game, key); }, false, small ? 46 : 40);
            item.TooltipText = small ? "" : card["name"].Str;
            hold.AddChild(item);
        }
        if (cards.Count > 8) hold.AddChild(Ui.Pad(Ui.Row(Ui.Button(_all ? "Show Less" : $"{cards.Count - 8} More", () => { _all = !_all; Callable.From(() => { if (IsInstanceValid(hold)) Table(hold, a); }).CallDeferred(); }, size: Step.Small), Ui.Space()), 0, 8, 0, 0));
    }

    // ---- names and pictures of cards ----
    J Known(string id) => Cards.GetValueOrDefault(_game + " " + id);

    async void Names(List<string> ids)
    {
        ids = [.. ids.Distinct().Where(id => !Cards.ContainsKey(_game + " " + id) && _asked.Add(id))];
        if (ids.Count == 0) return;
        try { foreach (var part in ids.Chunk(256)) foreach (var c in await Api.Post($"/games/{Api.Part(_game)}/preview", new Body { ["ids"] = part })) Cards[_game + " " + c["id"].Str] = c; }
        catch (ApiError) { foreach (var id in ids) _asked.Remove(id); return; }
        if (IsInstanceValid(this) && IsInsideTree()) Show(_d, true);
    }

    // ---- what the presses do ----
    void Decks(int side)
    {
        var run = _run;
        App.Try(async () =>
        {
            var decks = await Api.Get($"/me/balance/{run}/decks");
            if (!IsInstanceValid(this) || !IsInsideTree() || run != _run) return;
            var hold = new PanelContainer { CustomMinimumSize = new(0, Math.Min(App.Clear.Size.Y - 90, 760)) };
            hold.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
            void Put(int i)
            {
                hold.Clear();
                hold.AddChild(new DeckPreview(J.Of(new Body { ["game"] = _game, ["name"] = decks[i]["name"], ["zones"] = decks[i]["zones"] })));
            }
            Put(side);
            App.Dialog("Decks", Ui.Col(0, Ui.Pad(Ui.Choice(new[] { 0, 1 }.Select(i => (i, Short(decks[i]["name"].Str))), side, i => Callable.From(() => { if (IsInstanceValid(hold)) Put(i); }).CallDeferred()).Do(c => c.SizeFlagsHorizontal = SizeFlags.ShrinkBegin), 16, 10, 16, 10), hold), 780);
        });
    }

    bool _opening;
    async void Replay(int number)
    {
        if (_opening) return;
        _opening = true;
        try
        {
            var got = await Api.Post($"/me/balance/{_run}/duels/{number}/replay", new Body());
            if (IsInstanceValid(this) && IsInsideTree()) Route.Go($"/{_game}/replay/{Api.Part(got["id"].Str)}/test");
        }
        catch (ApiError e) { App.Say(e.Message, true); }
        _opening = false;
    }
}

/// <summary>The share of each deck, half marked, with the range the true share lies in under it.</summary>
public partial class BalanceBar : Control
{
    readonly bool _any;
    readonly float _share, _low, _high;
    public BalanceBar() { }
    public BalanceBar(bool any, float share, float low, float high) { (_any, _share, _low, _high) = (any, share, low, high); CustomMinimumSize = new(0, 38); SizeFlagsHorizontal = SizeFlags.ExpandFill; MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw()
    {
        var w = Size.X;
        const float y = 5, h = 20;
        DrawRect(new(0, y, w, h), Look.Line.A(.7f));
        if (_any)
        {
            var at = MathF.Round(w * _share);
            DrawRect(new(0, y, at, h), Look.Gold);
            DrawRect(new(at, y, w - at, h), Look.Blue);
            float a = MathF.Round(w * _low) + 1, b = MathF.Round(w * _high) - 1, foot = y + h + 9;
            DrawLine(new(a, foot), new(b, foot), Look.Muted, 2);
            DrawLine(new(a, foot - 5), new(a, foot + 1), Look.Muted, 2);
            DrawLine(new(b, foot - 5), new(b, foot + 1), Look.Muted, 2);
        }
        DrawRect(new(MathF.Round(w / 2) - 1, 0, 2, y * 2 + h), Look.Text);
    }
}

/// <summary>A duel that is being played, and its turn.</summary>
public partial class BalanceTurn : PanelContainer
{
    public BalanceTurn() { }
    public BalanceTurn(int number, int turn)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new(128, 36);
        AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Bg2.A(.8f), Look.Line2, 10, 1));
        AddChild(Ui.Row(12, Ui.Text(number.ToString(), null, 13, 700).Do(l => l.Grow()), Ui.Muted($"Turn {turn}")));
    }
    public override void _Process(double delta) => QueueRedraw();
    public override void _Draw()
    {
        var at = (float)(Time.GetTicksMsec() % 1600 / 1600.0);
        float w = Size.X - 2, wide = w * .35f, x = at * (w + wide) - wide;
        var from = Math.Max(0, x);
        DrawRect(new(1 + from, Size.Y - 3, Math.Max(0, Math.Min(w, x + wide) - from), 2), Look.Gold);
    }
}

/// <summary>One finding: a card or a deck, and what was seen.</summary>
public partial class BalanceFound : PanelContainer
{
    readonly Color _ink;
    public BalanceFound() { }
    public BalanceFound(string game, string image, bool card, string name, string text, Color ink)
    {
        _ink = ink;
        MouseFilter = MouseFilterEnum.Pass;
        AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Bg2.A(.75f)));
        var words = Ui.Col(3, Ui.Lines(name, null, 13, 700), Ui.Lines(text, Look.Muted)).Grow().Middle();
        Control? face = card ? CardUi.Picture(game, image).Do(p => { p.CustomMinimumSize = new(38, MathF.Round(38 * CardShape.Of(game).Tall)); p.SizeFlagsVertical = SizeFlags.ShrinkCenter; }) : null;
        AddChild(Ui.Pad(Ui.Row(12, face, words), 14, 8, 12, 8));
        if (image == "") return;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        var from = new Vector2(-99, -99);
        GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } b) return;
            if (b.Pressed) from = b.GlobalPosition; else if (from.DistanceTo(b.GlobalPosition) < 8) CardUi.Zoom(game, image);
        };
    }
    public override void _Draw() => DrawRect(new(0, 0, 4, Size.Y), _ink);
}

/// <summary>A finished duel: its number over the colour of who won. A press plays it.</summary>
public partial class BalanceDuel : BaseButton
{
    readonly int _number, _winner;
    readonly bool _fault;
    public BalanceDuel() { }
    public BalanceDuel(J duel, Func<int, string> named, Action play)
    {
        (_number, _winner, _fault) = (duel["number"].Int + 1, duel["winner"].None ? -1 : duel["winner"].Int, duel["fault"].Bool);
        CustomMinimumSize = new(0, App.Touch ? 40 : 34);
        Disabled = !duel["replay"].Bool;
        FocusMode = Disabled ? FocusModeEnum.None : FocusModeEnum.All; MouseFilter = MouseFilterEnum.Pass; MouseDefaultCursorShape = Disabled ? CursorShape.Arrow : CursorShape.PointingHand;
        var result = _fault ? "Broke Off" : _winner < 0 ? "Draw" : named(_winner) + " Wins";
        TooltipText = App.Touch ? "" : $"{result} · {duel["turns"].Int} turns";
        AccessibilityName = $"Duel {_number}, {result}";
        Pressed += play;
        MouseEntered += QueueRedraw; MouseExited += QueueRedraw; FocusEntered += QueueRedraw; FocusExited += QueueRedraw;
    }
    public override void _Draw()
    {
        var on = !Disabled && (IsHovered() && !App.Touch || HasFocus(true));
        var r = new Rect2(Vector2.Zero, Size);
        DrawRect(r, Look.Bg2.A(on ? 1 : .8f));
        Brush.Frame(GetCanvasItem(), r, on ? Look.Gold : Look.Line2);
        DrawRect(new(0, Size.Y - 3, Size.X, 3), _fault ? Look.Red : _winner switch { 0 => Look.Gold, 1 => Look.Blue, _ => Look.Line2 });
        var (font, size) = (Look.Sans(600), Look.Px(13));
        DrawString(font, new(0, (Size.Y - 3) / 2 + size * .36f), _number.ToString(), HorizontalAlignment.Center, Size.X, size, Disabled ? Look.Dim : on ? Look.Text : Look.Muted);
    }
}
