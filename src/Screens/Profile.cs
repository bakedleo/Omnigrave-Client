using Godot;

namespace Omnigrave.Screens;

/// <summary>A player's page: /profile, /profile/NAME, /profile/NAME/DECK, /profile/NAME/stats or /duels. Without a name it is one's own.</summary>
public partial class Profile : Screen
{
    static readonly string[] Audience = ["Only Me", "Friends", "Public"];

    string _tab = "", _game = "", _deckId = "";
    J _profile, _deck;
    int _asked, _askedDeck;
    bool _editing, _sharing;
    VBoxContainer _hold = null!, _detail = null!;
    ScrollContainer? _page;
    readonly Dictionary<string, Button> _rows = [];

    string Owner_ => Parts.Length > 0 && Parts[0] != "" ? Parts[0] : Session.Name;
    /// <summary>On a phone the whole page scrolls; elsewhere the deck list and the deck do.</summary>
    static bool Flowing => PageParts.Narrow || PageParts.Low;
    static float Gap => Flowing ? 10 : 16;

    /// <summary>The path of a player's page, or of one of their decks there.</summary>
    public static string At(string player, string? deck = null) => $"/profile/{Api.Part(player)}" + (deck is null ? "" : "/" + deck);
    /// <summary>The same as a link to send: it opens on the website and in today's app too.</summary>
    public static string Link(string player, string? deck = null) => Session.Info["address"].Or(Api.Server).TrimEnd('/') + "/#/profile?player=" + Api.Part(player) + (deck is null ? "" : "&deck=" + deck);

    public override void Build()
    {
        PageParts.Refit(this, () => (PageParts.Narrow, PageParts.Low, PageParts.Side));
        if (_tab == "")
        {
            _tab = Parts.Length > 1 && Parts[1] is "stats" or "duels" ? Parts[1] : "decks";
            if (Parts.Length > 1 && Guid.TryParse(Parts[^1], out _)) _deckId = Parts[^1];
        }
        var words = Ui.Input("Exact Username");
        words.MaxLength = 128;
        words.CustomMinimumSize = new(170, words.CustomMinimumSize.Y);
        var find = Ui.Button("Find Player", () => { if (words.Text.Trim() != "") Route.Go(At(words.Text.Trim())); });
        find.Disabled = true;
        words.TextChanged += t => find.Disabled = t.Trim() == "";
        words.TextSubmitted += _ => find.EmitSignal(BaseButton.SignalName.Pressed);
        if (!PageParts.Narrow) words.SizeFlagsHorizontal = SizeFlags.Fill;
        var head = PageParts.Heading("Player Profiles", Ui.Row(8, words, find, Ui.Button(PageParts.Narrow ? "Mine" : "My Profile", () => { if (Route.Path != "/profile") Route.Go("/profile"); })).Do(r => { if (PageParts.Narrow) r.Grow(); r.SizeFlagsVertical = SizeFlags.ShrinkCenter; }));
        _hold = Ui.Col((int)Gap);
        var col = Ui.Col((int)Gap, head, _hold);
        var side = PageParts.Side;
        if (Flowing) AddChild((_page = PageParts.Page(Ui.Pad(col, side, PageParts.Low ? 0 : 8, side, 16))).Fill());
        else { _page = null; _hold.GrowDown(); AddChild(Ui.Pad(col.Grow(true), side, 8, side, 20).Fill()); }
        if (_profile.None) Load(); else Draw_();
    }

    async void Load()
    {
        var mine = ++_asked;
        _hold.Clear().AddChild(Ui.Panel(null, PageParts.Loading()).Do(p => p.SizeFlagsVertical = SizeFlags.ShrinkBegin));
        try
        {
            var got = await Api.Post("/me/profile", new Body { ["name"] = Owner_ });
            if (!IsInstanceValid(this) || mine != _asked) return;
            _profile = got;
            if (_tab == "stats" && !got["canStats"].Bool || _tab == "duels" && !got["mine"].Bool) _tab = "decks";
            var wanted = _deckId;
            if (_deckId == "") _deckId = got["decks"][0]["id"].Str;
            _deck = default;
            Draw_();
            if (_deckId != "") View(_deckId);
            // On a phone the deck stands under the list: a link to one deck goes there.
            if (wanted != "" && PageParts.Narrow && _page is { } page) Callable.From(() => { if (IsInstanceValid(page) && IsInstanceValid(_detail)) page.EnsureControlVisible(_detail); }).CallDeferred();
        }
        catch (ApiError e)
        {
            if (IsInstanceValid(this) && mine == _asked) _hold.Clear().AddChild(Ui.Panel(null, PageParts.Failed(e.Message, Load)).Do(p => p.SizeFlagsVertical = SizeFlags.ShrinkBegin));
        }
    }

    void Draw_()
    {
        _hold.Clear();
        _rows.Clear();
        var p = _profile;
        if (_editing)
        {
            var edit = new ProfileEdit(p["settings"], saved => { _editing = false; if (saved) { _profile = default; Load(); } else Draw_(); });
            _hold.AddChild(Flowing ? edit : PageParts.Page(edit));
            return;
        }
        _hold.AddChild(Identity(p));
        List<(string, string)> tabs = [("decks", "Decks")];
        if (p["canStats"].Bool) tabs.Add(("stats", "Statistics"));
        if (p["mine"].Bool) tabs.Add(("duels", "Duels"));
        if (tabs.Count > 1)
        {
            var pick = Ui.Choice(tabs, _tab, t => { _tab = t; Callable.From(Draw_).CallDeferred(); }, wide: PageParts.Narrow);
            _hold.AddChild(PageParts.Narrow ? pick : Ui.Panel(null, Ui.Pad(Ui.Row(pick), 12, 8)).Do(x => x.SizeFlagsVertical = SizeFlags.ShrinkBegin));
        }
        void Page(Control c) => _hold.AddChild(Flowing ? c : PageParts.Page(Ui.Pad(c.Grow(), 0, 0, 0, 12)));
        if (_tab == "stats") Page(new ProfileStats(p["name"].Str, p["mine"].Bool));
        else if (_tab == "duels") _hold.AddChild(ProfileDuels.Make(!Flowing));
        else _hold.AddChild(Decks(p));
    }

    Control Identity(J p)
    {
        var mine = p["mine"].Bool;
        var narrow = PageParts.Narrow;
        var size = PageParts.Low ? 36 : narrow ? 44 : 72;
        var about = Ui.Col(3).Grow();
        about.Alignment = BoxContainer.AlignmentMode.Center;
        about.AddChild(Ui.Row(10, Ui.Lines(p["name"].Str, null, PageParts.Low ? 20 : narrow ? 22 : 28, 700).Do(l => { l.AddThemeFontOverride("font", Look.Display()); if (p["friend"].Bool) { l.AutowrapMode = TextServer.AutowrapMode.Off; l.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; } }), p["friend"].Bool ? Ui.Chip("Friend") : null));
        if (p["bio"].Str != "") about.AddChild(Ui.Lines(p["bio"].Str));
        List<string> facts = [];
        if (p["game"].Str != "") facts.Add("Favorite Game · " + DuelText.Game(p["game"].Str));
        // What others may see stands in Edit Profile on a phone.
        if (p["settings"].IsObject && !Flowing) { facts.Add("Deck Viewing · " + Audience[Math.Clamp(p["settings"]["view"].Int, 0, 2)]); facts.Add("Copies · " + Audience[Math.Clamp(p["settings"]["copy"].Int, 0, 2)]); }
        if (facts.Count > 0) about.AddChild(Ui.Flow(14, [.. facts.Select(f => Ui.Muted(f))]));
        var row = Ui.Row(narrow ? 10 : 20, new Face(p["name"].Str, mine ? Session.Me["picture"] : p["picture"], size), about);
        var game = _game != "" ? _game : p["decks"].FirstOrDefault(d => d["id"].Str == _deckId)["game"].Str;
        void Again() { _profile = default; Load(); }
        if (mine)
        {
            var edit = Ui.Button(narrow ? "" : "Edit Profile", () => { _editing = true; Draw_(); }, "gear");
            edit.TooltipText = edit.AccessibilityName = "Edit Profile";
            if (narrow) { edit.CustomMinimumSize = new(40, 40); edit.IconAlignment = HorizontalAlignment.Center; }
            row.AddChild(Ui.Row(8, LibrarySync.Button(game: game, small: narrow), edit).Do(r => { foreach (var b in r.GetChildren().OfType<Control>()) b.SizeFlagsVertical = SizeFlags.ShrinkCenter; }));
        }
        else if (p["friend"].Bool) row.AddChild(LibrarySync.Button(p["name"].Str, game, p["canCopy"].Bool, Again, narrow));
        return Ui.Panel(null, Ui.Pad(row, narrow ? 10 : 20, PageParts.Low ? 6 : narrow ? 8 : 18)).Do(x => x.SizeFlagsVertical = SizeFlags.ShrinkBegin);
    }

    Control Decks(J p)
    {
        var all = p["decks"].ToList();
        var games = all.Select(d => d["game"].Str).Distinct().ToList();
        if (!games.Contains(_game)) _game = "";
        var shown = all.Where(d => _game == "" || d["game"].Str == _game).ToList();
        var list = Ui.Col(0);
        var scroll = Ui.Scroll(list);
        var lazy = new PageLazy(scroll);
        var group = new ButtonGroup();
        foreach (var d in shown)
        {
            var id = d["id"].Str;
            var g = Session.Game(d["game"].Str);
            var face = new PageDeckFace(d);
            var name = Ui.Text(d["name"].Str, id == _deckId ? Look.Gold2 : null, 14, 700, cut: true);
            var b = Ui.Item(Ui.Row(10, face, Ui.Col(1, name, Ui.Text($"{g["name"].Or(d["game"].Str)} · {g["formats"].FirstOrDefault(f => f["id"].Str == d["format"].Str)["name"].Or(d["format"].Str)}", Look.Muted, 13, cut: true)).Grow().Do(c => c.Alignment = BoxContainer.AlignmentMode.Center)), null, height: 57);
            b.ToggleMode = true; b.ButtonGroup = group; b.ButtonPressed = id == _deckId;
            b.Toggled += on => { name.AddThemeColorOverride("font_color", on ? Look.Gold2 : Look.Text); if (on && id != _deckId) View(id); };
            lazy.Add(b, face.Load);
            _rows[id] = b;
            list.AddChild(b);
            list.AddChild(Ui.Line());
        }
        if (shown.Count == 0) list.AddChild(Ui.Pad(Ui.Lines(p["canView"].Bool ? "No synced decks yet." : "This player’s decks are private.", Look.Muted), 16, 12));
        var pick = games.Count > 0 ? Ui.Select(games.Select(g => (g, DuelText.Game(g))).Prepend(("", "All Games")), _game, g =>
        {
            _game = g;
            _deckId = all.FirstOrDefault(d => g == "" || d["game"].Str == g)["id"].Str;
            _deck = default;
            Callable.From(() => { Draw_(); if (_deckId != "") View(_deckId); }).CallDeferred();
        }) : null;
        var count = Ui.Text($"{shown.Count}", null, 13, 700);
        PanelContainer left;
        if (PageParts.Narrow) left = Ui.Panel(p["mine"].Bool ? "Your Decks" : "Shared Decks", scroll, count, pick?.Do(o => { o.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; o.SizeFlagsVertical = SizeFlags.ShrinkCenter; o.CustomMinimumSize = new(138, 34); }));
        else left = Ui.Panel(p["mine"].Bool ? "Your Decks" : "Shared Decks", Ui.Col(0, pick is null ? null : Ui.Pad(pick, 16, 12, 16, 6), scroll), count);
        _detail = Ui.Col((int)Gap).Grow(true);
        Detail();
        if (PageParts.Narrow)
        {
            left.CustomMinimumSize = new(0, Math.Min(380, 60 + Math.Max(1, shown.Count) * 58));
            _detail.CustomMinimumSize = new(0, 480);
            return Ui.Col((int)Gap, left, _detail);
        }
        left.SizeFlagsHorizontal = SizeFlags.Fill;
        left.CustomMinimumSize = new(Mathf.Clamp(PageParts.Room.X * .23f, 214, 340), 0);
        var row = Ui.Row((int)Gap, left, _detail).GrowDown();
        if (PageParts.Low) row.CustomMinimumSize = new(0, 330);
        return row;
    }

    async void View(string id)
    {
        var mine = ++_askedDeck;
        _deckId = id;
        _deck = default;
        _sharing = false;
        Detail();
        try
        {
            var got = await Api.Post("/me/profile/deck", new Body { ["name"] = _profile["name"].Str, ["deck"] = id });
            if (!IsInstanceValid(this) || mine != _askedDeck) return;
            _deck = got;
            Detail();
        }
        catch (ApiError e) { if (IsInstanceValid(this) && mine == _askedDeck) Detail(e.Message); }
    }

    void Detail(string? bad = null)
    {
        if (!IsInstanceValid(_detail) || _tab != "decks" || _editing) return;
        _detail.Clear();
        if (_deck.None)
        {
            var said = Ui.Lines(bad ?? (_deckId == "" ? "No deck selected" : "Loading"), bad is null ? Look.Dim : Look.Red2).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center);
            var middle = Ui.Col(12, said, bad is null ? null : Ui.Button("Refresh Profile", () => { _profile = default; _deckId = ""; Load(); }).Do(b => b.SizeFlagsHorizontal = SizeFlags.ShrinkCenter));
            middle.Alignment = BoxContainer.AlignmentMode.Center;
            _detail.AddChild(Ui.Panel(null, Ui.Pad(middle, 16, 16)));
            return;
        }
        var d = _deck;
        var (id, game) = (d["id"].Str, d["game"].Str);
        var known = !Session.Game(game).None;
        PanelContainer Bar(params Control?[] parts) => Ui.Panel(null, Ui.Pad(Ui.Flow(10, parts), 12, 8)).Do(x => x.SizeFlagsVertical = SizeFlags.ShrinkBegin);
        var title = Ui.Text(DuelText.Game(game), null, 13, 700, cut: true).Do(l => l.CustomMinimumSize = new(76, 32));
        if (_profile["mine"].Bool)
            _detail.AddChild(Bar(title, known ? Ui.Button("Edit Deck", () => Route.Go($"/{game}/deck/{id}")) : null,
                _profile["settings"]["view"].Int > 0 ? Ui.Button("Share Deck", () => { _sharing = !_sharing; Detail(); }, primary: true) : Ui.Button("Enable Sharing", () => { _editing = true; Draw_(); })));
        else _detail.AddChild(Bar(title, _profile["canCopy"].Bool ? Ui.Button("Save a Copy", () => Copy(d), primary: true) : Ui.Muted("View Only").Do(l => l.SizeFlagsVertical = SizeFlags.ShrinkCenter)));
        if (_sharing) _detail.AddChild(Bar(Share(id)));
        if (known) _detail.AddChild(new DeckPreview(d));
        else _detail.AddChild(Ui.Panel(d["name"].Str, Ui.Scroll(Ui.Pad(Ui.Col([.. d["zones"].Pairs.Select(z => Ui.Lines($"{z.Name} · {z.Value.Count}"))]), 16, 12))));
    }

    /// <summary>Who may open a link to this deck, and ways to send it.</summary>
    Control[] Share(string id)
    {
        var link = Link(_profile["name"].Str, id);
        var friend = "";
        Button send = null!;
        send = Ui.Button("Send Link", () => { send.Disabled = true; App.Try(async () => { try { await Api.Post("/me/chat/send", new Body { ["name"] = friend, ["text"] = link }); App.Say("Deck Link Sent to " + friend); _sharing = false; if (IsInstanceValid(this)) Detail(); } finally { if (IsInstanceValid(send)) send.Disabled = false; } }); }, primary: true);
        send.Disabled = true;
        var room = Ui.Row(0).Do(r => { r.CustomMinimumSize = new(160, 0); if (PageParts.Narrow) r.Grow(); });
        void Friends(IEnumerable<string> names) => room.Clear().AddChild(Ui.Select(names.Select(n => (n, n)).Prepend(("", "Choose Friend")), friend, f => { friend = f; send.Disabled = f == ""; }));
        Friends([]);
        App.Try(async () => { var got = await Api.Get("/me/friends"); if (IsInstanceValid(room)) Friends(got["friends"].Select(f => f["name"].Str)); });
        return [Ui.Muted(_profile["settings"]["view"].Int == 1 ? "Friends Only" : "Public").Do(l => { l.Grow(); l.CustomMinimumSize = new(90, 32); }),
            Ui.Button("Copy Link", () => { DisplayServer.ClipboardSet(link); App.Say("Deck Link Copied"); _sharing = false; Detail(); }, "link"), room, send];
    }

    void Copy(J d) => App.Try(async () =>
    {
        var fresh = await Api.Post("/me/profile/deck", new Body { ["name"] = _profile["name"].Str, ["deck"] = d["id"].Str, ["rev"] = d["rev"].Int, ["copy"] = true });
        var game = fresh["game"].Str;
        var taken = (await Api.Get("/decks"))["decks"].Where(x => x["game"].Str == game && !x["deleted"].Bool).Select(x => x["name"].Str.ToLowerInvariant()).ToHashSet();
        var name = fresh["name"].Str;
        for (var i = 2; taken.Contains(name.ToLowerInvariant()); i++) name = $"{fresh["name"].Str[..Math.Min(54, fresh["name"].Str.Length)]} ({i})";
        await Api.Put("/decks/" + Guid.NewGuid(), new Body { ["game"] = game, ["name"] = name, ["format"] = fresh["format"].Str, ["zones"] = fresh["zones"], ["cover"] = fresh["cover"].None ? null : fresh["cover"].Str, ["line"] = fresh["line"].Str, ["base"] = 0 });
        App.Say($"Saved {name} to {DuelText.Game(game)}");
    });
}
