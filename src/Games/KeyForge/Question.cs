using Godot;

namespace Omnigrave.Games.KeyForge;

/// <summary>The open question in a few words, and the answers that are no card and no place on the table. Houses and keys are big buttons.</summary>
partial class Question : VBoxContainer
{
    public Question() { }
    /// <param name="about">The name of the card that asks.</param>
    /// <param name="form">"low", a phone held sideways, has a narrow column; "tall" has room for a short answer beside the words.</param>
    public Question(Board b, Prompt p, IReadOnlyList<int> picks, string about, string form, Action<Option> choose, Action send)
    {
        var low = form == "low";
        AddThemeConstantOverride("separation", 8);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var title = p.Title(b);
        var said = Ui.Title(title, 15, Look.Gold);
        said.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        if (form == "tall" && !p.Many && !p.Big && p.Buttons.ToList() is { Count: 1 or 2 } few && few.All(o => Prompt.Label(o).Length < 16)
            && said.GetThemeFont("font").GetStringSize(said.Text, fontSize: said.GetThemeFontSize("font_size")).X < App.Clear.Size.X - 36 - few.Sum(Beside) - 8 * few.Count)
        {
            said.AutowrapMode = TextServer.AutowrapMode.Off;
            var row = Ui.Row(8, Ui.Col(2, said, about != "" && !title.Contains(about) ? Ui.Text(about, Look.Muted, 12, 500, true) : null).Do(c => { c.Alignment = AlignmentMode.Center; c.Grow(); }));
            foreach (var o in few) row.AddChild(Small(o, picks.Contains(o.Id), choose).Do(x => { x.AutowrapMode = TextServer.AutowrapMode.Off; x.SizeFlagsHorizontal = SizeFlags.Fill; x.CustomMinimumSize = new(Beside(o), 44); }));
            AddChild(row);
            return;
        }
        AddChild(p.Many ? Ui.Row(8, said.Grow(), Ui.Text($"{picks.Count} / {p.Max}", null, 14, 700)) : said);
        if (about != "" && !title.Contains(about)) AddChild(Ui.Text(about, Look.Muted, 12, 500, true));

        var answers = p.Buttons.ToList();
        if (answers.Count > 0)
        {
            var (columns, tall) = !p.Big ? (p.Kind == "number" ? 4 : p.Kind == "option" ? 1 : answers.Count > 1 ? 2 : 1, 34f)
                : low && answers.Count < 5 ? (1, 38f) : answers.Count == 4 ? (2, 72f) : answers.Count >= 10 ? (3, 46f) : (Math.Min(3, answers.Count), 72f);
            var side = low && answers.Count < 5;
            var grid = new GridContainer { Columns = columns };
            grid.AddThemeConstantOverride("h_separation", 6);
            grid.AddThemeConstantOverride("v_separation", 6);
            foreach (var o in answers) grid.AddChild(p.Big ? Big(o, tall, side, choose) : Small(o, picks.Contains(o.Id), choose));
            AddChild(answers.Count is >= 5 and < 10 && p.Big ? Ui.Scroll(grid).High(Math.Min(252, 78 * ((answers.Count + 2) / 3))) : grid);
        }
        if (p.Many) AddChild(Ui.Button("OK", send, primary: true).Do(x => x.Disabled = picks.Count < p.Min));
    }

    static float Beside(Option o) => o.Kind == "tide" ? 196 : App.Clear.Size.X < 600 ? 104 : 168;
    static Button Small(Option o, bool picked, Action<Option> choose)
    {
        var b = Ui.Button(Prompt.Label(o), () => choose(o), primary: picked || o.Kind is "yes" or "keep");
        b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        b.CustomMinimumSize = new(40, 34);
        // A wrapping button doesn't say how high it has to be.
        b.Resized += () => { if (b.AutowrapMode != TextServer.AutowrapMode.Off) b.CustomMinimumSize = new(40, Math.Max(34, b.GetThemeFont("font").GetMultilineStringSize(b.Text, HorizontalAlignment.Center, Math.Max(20, b.Size.X - 22), b.GetThemeFontSize("font_size")).Y + 14)); };
        // Raising the tide costs three chains.
        if (o.Kind == "tide") { b.Icon = Symbols.Get("tide", 16); b.AddChild(Ui.Row(3, Symbols.Icon("chain", 14, true, Look.Light ? Look.Muted : null), Ui.Text("3", Look.Muted, 13, 700)).Do(r => { r.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterRight); r.GrowHorizontal = GrowDirection.Begin; r.OffsetRight = -9; Ui.Quiet(r); })); }
        return b;
    }

    static Button Big(Option o, float tall, bool side, Action<Option> choose)
    {
        var b = Ui.Button("", () => choose(o));
        b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        b.CustomMinimumSize = new(0, tall);
        b.AccessibilityName = Prompt.Label(o);
        var size = side ? 24 : tall > 60 ? 30 : 22;
        var icon = o.Kind == "key" ? Symbols.Icon("key", size, false, Plate.Ink(o.Target != "" ? o.Target : o.Label.ToLowerInvariant())) : Symbols.Icon(Names.HouseId(o.Target != "" ? o.Target : o.Label), size);
        var name = Ui.Text(Prompt.Label(o), null, side ? 13 : tall > 60 ? 12 : 11, 600, true);
        name.HorizontalAlignment = side ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        // A long house name gets smaller letters instead of being cut.
        var letters = side ? 13 : tall > 60 ? 12 : 11;
        name.Resized += () =>
        {
            var fit = letters;
            while (fit > 9 && name.GetThemeFont("font").GetStringSize(name.Text, fontSize: fit).X > name.Size.X) fit--;
            if (fit != name.GetThemeFontSize("font_size")) name.AddThemeFontSizeOverride("font_size", fit);
        };
        icon.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        BoxContainer inside = side ? Ui.Row(10, icon, name) : Ui.Col(tall > 60 ? 6 : 3, icon, name);
        inside.Alignment = AlignmentMode.Center;
        var pad = Ui.Pad(inside, side ? 10 : 4, 4).Fill();
        Ui.Quiet(pad);
        b.AddChild(pad);
        return b;
    }
}

/// <summary>Name a card: any of both decks, found by typing. A press names it.</summary>
partial class NamePicker : VBoxContainer
{
    public NamePicker() { }
    /// <param name="typed">What was typed before the window was drawn again; `keep` hears each change.</param>
    public NamePicker(Prompt p, Action<Option> choose, Action<string> look, Catalog cards, string typed, Action<string> keep)
    {
        AddThemeConstantOverride("separation", 8);
        CustomMinimumSize = new(Math.Min(360, App.Clear.Size.X - 48), 0);
        var list = Ui.Col(0);
        var rows = Ui.Scroll(list).High(Math.Min(320, App.Clear.Size.Y * .45f));
        List<Option> found = [];
        void Fill(string typed)
        {
            found = p.Find(typed);
            list.Clear();
            foreach (var o in found)
            {
                var card = cards.Find(o.Target) ?? cards.Cards.Find(c => c.Name == o.Label);
                var row = Ui.Item(Ui.Row(8, card is { Houses: [var h, ..] } ? Symbols.Icon(h, 16) : null, Ui.Text(o.Label, null, 13, 600, true)), () => choose(o), false, App.Touch ? 40 : 30);
                if (card is not null) row.MouseEntered += () => look(card.Id);
                list.AddChild(row);
            }
            rows.ScrollVertical = 0;
        }
        var search = Ui.Search("Card Name", t => { keep(t); Fill(t); });
        search.Text = typed;
        search.TextSubmitted += _ => { if (found.Count > 0 && search.Text.Trim() != "") choose(found[0]); };
        this.With(search, rows);
        foreach (var o in p.Buttons.Where(o => o.Kind != "name")) AddChild(Ui.Button(Prompt.Label(o), () => choose(o)).Do(b => b.SizeFlagsHorizontal = SizeFlags.ShrinkEnd));
        Fill(typed);
        if (!App.Touch) search.TreeEntered += () => Callable.From(() => { if (IsInstanceValid(search)) { search.GrabFocus(); search.CaretColumn = search.Text.Length; } }).CallDeferred();
    }
}
