using System.Text.RegularExpressions;
using Godot;

namespace Omnigrave.Screens;

/// <summary>A small picture of a deck: its cover card over the deck sign.</summary>
public partial class PageDeckFace : Control
{
    readonly CardArt? _art;
    readonly string _path = "";
    public PageDeckFace() { }
    public PageDeckFace(J deck, float wide = 32)
    {
        CustomMinimumSize = new(wide, Mathf.Round(wide * CardArt.Tall));
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
        if (deck["cover"].Str is { Length: > 0 } cover) { _path = $"/content/art/{deck["game"].Str}/small/{Api.Part(cover)}"; AddChild((_art = new CardArt("")).Fill()); _art.Draw += QueueRedraw; }
    }
    /// <summary>Asks for the picture. Lists call this for the rows in sight.</summary>
    public void Load() => _art?.Show(_path);
    public override void _Draw()
    {
        if (_art?.Texture is not null) return;
        var r = new Rect2(Vector2.Zero, Size);
        DrawRect(r, Look.Bg2);
        Brush.Frame(GetCanvasItem(), r, Look.Line);
        DrawTexture(Look.Icon("deck", 16), ((Size - new Vector2(16, 16)) / 2).Round(), Look.Dim);
    }
}

/// <summary>What is in a deck, to look at: its parts, its cards and the chosen one large.</summary>
public partial class DeckPreview : PanelContainer
{
    readonly string _game = "";
    readonly List<(string Id, List<string> Cards)> _zones = [];
    readonly Dictionary<string, J> _cards = [];
    string _zone = "", _words = "", _focus = "";
    int _face;
    float _ratio = 1f / CardArt.Tall;
    readonly HFlowContainer _tabs = Ui.Flow(5);
    readonly VBoxContainer _list = Ui.Col(0), _about = Ui.Col(7);
    ScrollContainer _inlist = null!, _inabout = null!;
    CardArt? _picture;

    public DeckPreview() { }
    /// <summary>`deck` as the server gives a whole deck: game, name, zones.</summary>
    public DeckPreview(J deck)
    {
        _game = deck["game"].Str;
        foreach (var (zone, ids) in deck["zones"].Pairs) if (ids.Count > 0) _zones.Add((zone, [.. ids.Strings.Select(id => id.Split('@')[0])]));
        this.Grow(true);
        var search = Ui.Search("Search Cards", w => { _words = w.Trim(); List(); });
        _inlist = Ui.Scroll(_list);
        _inabout = Ui.Scroll(_about);
        _inabout.Resized += Fit;
        var name = Ui.Text(deck["name"].Str, null, 16, 700, cut: true);
        var head = new PanelContainer { CustomMinimumSize = new(0, 46) }.With(name);
        head.AddThemeStyleboxOverride("panel", LookTheme.Pad(new RuleBox(), 16));
        AddChild(Ui.Col(0, head, Ui.Pad(_tabs, 12, 10),
            Ui.Pad(Ui.Row(12, Ui.Col(7, search, _inlist).Grow(true, 1), _inabout.Grow(true, .93f)).GrowDown(), 12, 0, 12, 12)));
        Tabs(); List();
        Ask();
    }

    async void Ask()
    {
        try
        {
            var skin = await Content.Json(_game, "client/skin.json");
            if (!IsInstanceValid(this)) return;
            if (skin["card"]["height"].Num > 0) _ratio = (float)(skin["card"]["width"].Num / skin["card"]["height"].Num);
        }
        catch (ApiError) { }
        try
        {
            foreach (var part in _zones.SelectMany(z => z.Cards).Distinct().Chunk(256))
            {
                var rows = await Api.Post($"/games/{Api.Part(_game)}/preview", new Body { ["ids"] = part });
                if (!IsInstanceValid(this)) return;
                foreach (var c in rows) _cards[c["id"].Str] = c;
            }
        }
        catch (ApiError) { }
        if (IsInstanceValid(this)) List();
    }

    void Tabs()
    {
        _tabs.Clear();
        void Tab(string id, string name, int count)
        {
            var on = id == _zone;
            var b = Ui.Button($"{name} {count}", () => { _zone = id; Callable.From(() => { Tabs(); List(); }).CallDeferred(); }, size: Step.Small);
            b.ToggleMode = true; b.ButtonPressed = on;
            b.AddThemeColorOverride("font_color", Look.Muted);
            var face = LookTheme.Pad(new ChosenBox(), 8);
            b.AddThemeStyleboxOverride("pressed", face); b.AddThemeStyleboxOverride("hover_pressed", face);
            _tabs.AddChild(b);
        }
        Tab("", "All", _zones.Sum(z => z.Cards.Count));
        foreach (var (id, cards) in _zones) Tab(id, Session.Game(_game)["zones"].FirstOrDefault(z => z["id"].Str == id)["name"].Or(id), cards.Count);
    }

    void List()
    {
        _list.Clear();
        var lazy = _inlist.GetChildren(true).OfType<PageLazy>().FirstOrDefault() ?? new PageLazy(_inlist);
        List<(string Id, int Count)> shown = [.. _zones.Where(z => _zone == "" || z.Id == _zone).SelectMany(z => z.Cards).GroupBy(id => id).Select(g => (g.Key, g.Count()))
            .Where(c => _words == "" || $"{c.Key} {_cards.GetValueOrDefault(c.Key)["name"].Str}".Contains(_words, StringComparison.OrdinalIgnoreCase))];
        if (shown.Count == 0) { _list.AddChild(Ui.Muted("No cards")); _focus = ""; About(); return; }
        if (shown.All(c => c.Id != _focus)) { _focus = shown[0].Id; _face = 0; }
        var group = new ButtonGroup();
        foreach (var (id, count) in shown)
        {
            var c = _cards.GetValueOrDefault(id);
            CardArt? art = null;
            var name = Ui.Lines(c["name"].Or(id), id == _focus ? Look.Gold2 : null, 13);
            if (!PageParts.Narrow && c["image"].Str is { Length: > 0 } image)
            {
                art = new CardArt("") { CustomMinimumSize = new(32, 32 / _ratio), SizeFlagsVertical = SizeFlags.ShrinkCenter };
                var pic = art;
                lazy.Add(pic, () => pic.Show($"/content/art/{_game}/small/{Api.Part(image)}"));
            }
            var row = Ui.Row(8, art, name, Ui.Text("×" + count, null, 13, 700));
            var b = Ui.Item(row, null, height: art is null ? 40 : 32 / _ratio + 10);
            Tall(b, row);
            b.ToggleMode = true; b.ButtonGroup = group; b.ButtonPressed = id == _focus;
            b.Toggled += on => { name.AddThemeColorOverride("font_color", on ? Look.Gold2 : Look.Text); if (!on || _focus == id) return; _focus = id; _face = 0; Callable.From(About).CallDeferred(); };
            _list.AddChild(b);
            _list.AddChild(Ui.Line());
        }
        About();
    }

    /// <summary>A row as high as what stands in it, when a name needs two lines.</summary>
    static void Tall(Button b, Control row)
    {
        var least = b.CustomMinimumSize.Y;
        row.MinimumSizeChanged += () => { var h = Math.Max(least, row.GetCombinedMinimumSize().Y + 10); if (!Mathf.IsEqualApprox(h, b.CustomMinimumSize.Y)) b.CustomMinimumSize = new(0, h); };
    }

    void About()
    {
        _about.Clear();
        _picture = null;
        if (_focus == "") return;
        var printing = _cards.GetValueOrDefault(_focus);
        List<J> faces = printing["faces"].Count > 0 ? [printing, .. printing["faces"]] : [printing];
        var c = faces[Math.Min(_face, faces.Count - 1)];
        if (faces.Count > 1)
            _about.AddChild(Ui.Choice(faces.Select((f, i) => (i, i == 0 ? "Front" : f["type"].Str + (faces.Count > 2 ? $" {i}" : ""))), _face, i => { _face = i; Callable.From(About).CallDeferred(); }).Do(x => x.SizeFlagsHorizontal = SizeFlags.ShrinkCenter));
        if (c["image"].Str is { Length: > 0 } image)
        {
            var path = $"/content/art/{_game}/full/{Api.Part(image)}";
            _picture = new CardArt(path) { MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseDefaultCursorShape = CursorShape.PointingHand };
            var pressed = false;
            _picture.GuiInput += e => { if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } m) { if (m.Pressed) pressed = true; else if (pressed) { pressed = false; Zoom(path); } } else if (e is InputEventMouseMotion { ButtonMask: not 0 } d && d.Relative.Length() > 6) pressed = false; };
            _about.AddChild(_picture);
            Fit();
        }
        Label Mid(Label l) { l.HorizontalAlignment = HorizontalAlignment.Center; return l; }
        _about.AddChild(Mid(Ui.Lines(c["name"].Or(_focus), null, 15, 700)));
        _about.AddChild(Mid(Ui.Lines((c.Has("type") ? c["type"].Str + " · " : "") + c["id"].Or(_focus), Look.Muted)));
        if (c.Has("atk") || c.Has("def")) _about.AddChild(Mid(Ui.Lines(string.Join("   ", new[] { c.Has("atk") ? "ATK " + c["atk"].Str : "", c.Has("def") ? "DEF " + c["def"].Str : "" }.Where(s => s != "")), null, 12, 700)));
        if (c["text"].Str is { Length: > 0 } text) _about.AddChild(new CardWords(_game, text));
    }

    void Fit()
    {
        if (_picture is null) return;
        var wide = Mathf.Floor(Math.Max(60, Math.Min(_inabout.Size.X - 8, Math.Max(96, Math.Min(PageParts.Room.Y * .32f, _inabout.Size.Y * .69f)))));
        _picture.CustomMinimumSize = new(wide, Mathf.Round(wide / _ratio));
    }

    /// <summary>The card as large as the screen allows. A press anywhere closes it.</summary>
    void Zoom(string path)
    {
        var high = Math.Min(PageParts.Room.Y - 40, (PageParts.Room.X - 40) / _ratio);
        Action close = () => { };
        var big = new CardArt(path) { CustomMinimumSize = new(high * _ratio, high), MouseFilter = MouseFilterEnum.Stop };
        big.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }) close(); };
        close = App.Dialog(null, big, high * _ratio);
        if (big.FindParent("*") is not null) for (var p = big.GetParent(); p is not null and not ColorRect; p = p.GetParent()) if (p is PanelContainer plate) plate.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
    }
}

/// <summary>A card's text with the game's symbols in it.</summary>
public partial class CardWords : RichTextLabel
{
    public CardWords() { }
    public CardWords(string game, string text)
    {
        FitContent = true; BbcodeEnabled = false; ScrollActive = false; SizeFlagsHorizontal = SizeFlags.ExpandFill; MouseFilter = MouseFilterEnum.Pass;
        AddThemeColorOverride("default_color", Look.Muted);
        AddText(text);
        if (text.Contains('{')) Symbols(game, text);
    }

    async void Symbols(string game, string text)
    {
        try
        {
            var names = (await Content.Json(game, "client/skin.json"))["symbols"];
            Dictionary<string, string> codes = [];
            foreach (var (code, name) in names.Pairs) { codes[code] = code; codes[name.Str] = code; }
            Dictionary<string, Texture2D> pictures = [];
            foreach (Match m in Token().Matches(text))
                if (codes.TryGetValue(m.Groups[1].Value, out var code) && !pictures.ContainsKey(code))
                    try { if (Art.Decode(await Content.Bytes(game, $"data/symbols/{code}.webp")) is { } image) pictures[code] = ImageTexture.CreateFromImage(image); } catch (ApiError) { }
            if (!IsInstanceValid(this) || pictures.Count == 0) return;
            Clear();
            var at = 0;
            var size = Look.Px(16);
            foreach (Match m in Token().Matches(text))
            {
                if (!codes.TryGetValue(m.Groups[1].Value, out var code) || !pictures.TryGetValue(code, out var picture)) continue;
                AddText(text[at..m.Index]);
                AddImage(picture, size, size, null, InlineAlignment.Center, tooltip: names[code].Str);
                at = m.Index + m.Length;
            }
            AddText(text[at..]);
        }
        catch (ApiError) { }
    }
    [GeneratedRegex(@"\{([A-Za-z0-9]+)\}")] private static partial Regex Token();
}
