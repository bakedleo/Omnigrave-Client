using Godot;

namespace Omnigrave.Games.Fow;

/// <summary>What Force of Will puts into the panels of the duel screen. Each makes its controls anew from the duel's state.</summary>
public static class FowPanels
{
    static Button Small(string text, Action press, bool primary = false) => Wrap(Ui.Button(text, press, primary: primary, size: Step.Small));
    static Button Wrap(Button b)
    {
        // Outside the tree it knows its look only when told.
        b.Theme = Look.Sheet;
        b.CustomMinimumSize = new(Math.Min(130, b.GetCombinedMinimumSize().X), b.CustomMinimumSize.Y);
        b.Theme = null;
        b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return b.Grow();
    }

    /// <summary>A button whose words may hold symbols.</summary>
    static Button Worded(string text, Action press, bool primary = false)
    {
        var parts = FowSymbols.Split(text).ToList();
        if (parts.All(p => p.Picture is null)) return Wrap(Ui.Button(text, press, primary: primary));
        var b = Ui.Button("", press, primary: primary);
        var row = Ui.Row(2).Do(r => r.Alignment = BoxContainer.AlignmentMode.Center);
        foreach (var (t, picture) in parts) row.AddChild(picture is null ? Ui.Text(t.Trim(), primary ? Look.OnGold : Look.Text, 13, 600) : FowSymbols.Icon(t));
        b.AddChild(row.Fill());
        Ui.Quiet(row);
        b.CustomMinimumSize = new(row.GetCombinedMinimumSize().X + 20, b.CustomMinimumSize.Y);
        return b.Grow();
    }

    /// <summary>The buttons out of their flow, each as wide as its words, to stand in one line beside others.</summary>
    static List<Control> Loosened(Control from)
    {
        var all = from.GetChildren().OfType<Control>().ToList();
        foreach (var c in all)
        {
            from.RemoveChild(c);
            c.SizeFlagsHorizontal = Control.SizeFlags.Fill;
            if (c is Button { Text: not "" } b) { b.AutowrapMode = TextServer.AutowrapMode.Off; b.CustomMinimumSize = new(0, b.CustomMinimumSize.Y); }
        }
        return all;
    }

    static float Long(Control c, string text) { c.Theme = Look.Sheet; var x = c.GetThemeFont("font").GetStringSize(text, fontSize: c.GetThemeFontSize("font_size")).X; c.Theme = null; return x; }

    /// <summary>Whether these words and the buttons have room in one line of an upright phone. Words break for the whole width, so they must fit as they are.</summary>
    static bool Fits(Label words, Control buttons) => Long(words, words.Text) + 10
        + buttons.GetChildren().OfType<Control>().Sum(c => 6 + (c is Button { Text: not "" } b ? Long(b, b.Text) + 30 : c.CustomMinimumSize.X)) <= App.It.Size.X - 28;

    /// <summary>The open question: what it asks, what is paid, and its buttons.</summary>
    /// <param name="endTurn">Asks first when the player wants that.</param>
    public static List<Control> Question(FowDuel d, Action<FowOption> endTurn, bool phone = false, bool tall = false)
    {
        List<Control> all = [];
        if (d.Board is not { } b || !d.Asked && d.Pay is null) return all;
        var said = false;
        var quiet = d.Goes == FowDuel.Auto.Quiet;
        if (d.Pay is { } pay)
        {
            all.Add(Ui.Lines(pay.Card.Name, Look.Gold, 14, 700));
            all.Add(Ui.Flow(12, Ui.Row(5, Ui.Muted("Cost"), FowParts.Symbols(pay.Cost)), Ui.Row(5, Ui.Muted($"{pay.Remaining} Left"), FowParts.Symbols(pay.Left))));
        }
        else if (!quiet)
        {
            var title = d.Title;
            var line = title.Contains('{') ? (Control)FowSymbols.Text(title, 15, Look.Gold, 700) : Ui.Title(title, 15, Look.Gold).Do(l => { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.Grow(); });
            // Upright the buttons say it already, and there is little room.
            said = tall && d.MyMain && !d.Many && b.Chase.Count == 0 && d.Loose.Any();
            if (said) line.Free(); else all.Add(d.Many ? Ui.Row(8, line, Ui.Text($"{d.Picks.Count} / {d.Max}", null, 14, 700)) : line);
            var fighter = d.At.Phase == "battle" && b.Chase.Count == 0 && d.Kind == "main" ? b.Field.Find(c => c.Key == (b.Battle?.Attacker ?? d.AttackWith)) : null;
            if (b.Asking is { } asking) all.Add(Ui.Text(asking.Name, Look.Muted, 12, 500, true));
            else if (fighter is not null) all.Add(Ui.Text(fighter.Name + (b.Battle is { Blocker: null, Attacked: ['p', ..] } ? " · Direct Attack" : ""), Look.Muted, 12, 500, true));
            // Moving an addition: copies of one card differ only in what they lie on.
            var moves = d.Options.Where(o => o.Kind == "card" && o.Label is "Move addition" or "New host").Select(o => (Option: o, Card: b.Field.Find(c => c.Key == o.Target))).Where(x => x.Card is not null).ToList();
            for (var i = 0; i < moves.Count; i++)
            {
                var (o, c) = (moves[i].Option, moves[i].Card!);
                var host = b.Field.Find(h => h.Key == c.Added);
                all.Add(Ui.Item(Ui.Col(0, Ui.Text($"{i + 1}. {c.Name}", null, 13, 600, true), Ui.Text((c.Controller == d.Me ? "Yours" : "Opponent's") + (host is null ? "" : " · on " + host.Name), Look.Muted, 11, 500, true)).Do(x => x.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter), () => d.Choose(o)).Do(x => x.ThemeTypeVariation = ""));
            }
        }
        if (!d.Asked) return all;
        var buttons = Ui.Flow(6).Grow();
        var skip = d.Plan is null && b.Battle is not null && b.Chase.Count == 0 ? d.Shortcut : null;
        if (skip is not null) buttons.AddChild(Worded(skip, d.Advance, true));
        foreach (var o in d.Loose) buttons.AddChild(Worded(d.NameOf(o), () => { if (d.MyMain && o.Kind == "pass") endTurn(o); else d.Choose(o); }, o.Kind == "pass" && skip is null && !(phone && d.Shortcut is not null) || d.Picks.Contains(o.Id)));
        if (d.CanDecline) buttons.AddChild(Worded("Decline", d.Decline));
        if (d.Many) buttons.AddChild(Worded(d.Title == "Mulligan" ? d.Picks.Count > 0 ? "Mulligan" : "Keep" : "OK", d.Confirm, true).Do(x => x.Disabled = d.Picks.Count < d.Min));
        if (buttons.GetChildCount() == 0) buttons.Free();
        // Upright they stand beside the cost.
        else if (tall && d.Pay is not null && all.Count > 0 && Fits((Label)all[0], buttons))
        {
            var words = Ui.Col(6, [.. all]).Grow();
            buttons.SizeFlagsHorizontal = Control.SizeFlags.Fill; buttons.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
            return [Ui.Row(10, words, Ui.Row(6, [.. Loosened(buttons)]).Do(r => { r.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd; buttons.Free(); }))];
        }
        // Room for the passing below it, without the own life going under.
        else if (tall && !said && !d.Many && all.Count == 1 && all[0] is Label one && Fits(one, buttons))
        {
            buttons.SizeFlagsHorizontal = Control.SizeFlags.Fill; all[0].SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            return [Ui.Row(10, all[0].Grow(), Ui.Row(6, [.. Loosened(buttons)]).Do(_ => buttons.Free()))];
        }
        else all.Add(buttons);
        return all;
    }

    /// <summary>Passing ahead, in the side panel: where to, or how to stop. Null when there is nothing to choose.</summary>
    public static Control? Passing(FowDuel d)
    {
        if (d.Plan is { } on) return Ui.Col(6, Ui.Text(on.OnlyChase ? "Passing This Chase" : on.Label + " · Active", Look.Gold, 12, 600, true), Small("Stop Passing", d.Stop));
        var stops = d.Stops.Where(s => s.Kind != FowPass.Until.Entry).OrderBy(s => s.Kind).ToList();
        var chase = d.Board?.Chase.Count > 0 && d.Shortcut is not null;
        if (stops.Count == 0 && !chase) return null;
        var grid = new GridContainer { Columns = 2 }.Grow();
        grid.AddThemeConstantOverride("h_separation", 4); grid.AddThemeConstantOverride("v_separation", 4);
        if (chase) grid.AddChild(Small("Chase Clears", d.Advance));
        foreach (var s in stops) grid.AddChild(Small(s.Short, () => d.Begin(s)).Do(b => b.TooltipText = s.Label));
        foreach (var b in grid.GetChildren().OfType<Button>()) b.CustomMinimumSize = new(70, App.Touch ? 36 : 27);
        return Ui.Col(6, Ui.Caps("Pass Until", Look.Gold), grid);
    }

    /// <summary>The same in one or two buttons, for a phone: the shortcut, and a menu of the rest.</summary>
    public static Control? PassingSmall(FowDuel d)
    {
        if (d.Plan is { } on) return Ui.Row(6, Ui.Text(on.OnlyChase ? "Passing This Chase" : on.Label, Look.Gold, 12, 600, true).Grow(), Ui.Button("Stop Passing", d.Stop, size: Step.Small));
        var short_ = d.Board is { Battle: not null, Chase.Count: 0 } ? null : d.Shortcut;
        var stops = d.Stops;
        if (short_ is null && stops.Count == 0) return null;
        var row = Ui.Flow(6).Grow();
        if (short_ is not null) row.AddChild(Small(short_, d.Advance, true));
        if (stops.Count > 0)
        {
            Button more = null!;
            more = Small("Pass Options", () => App.Menu(more, Ui.Pad(Ui.Col(3, [Ui.Title("Pass Until", 15, Look.Gold2), .. stops.Select(s => Ui.Item(Ui.Lines(s.Label.Replace("Pass Until ", ""), null, 13, 600), () => { App.Uncover(); d.Begin(s); }, false, 38))]), 10, 10)));
            row.AddChild(more);
        }
        return row;
    }

    /// <summary>What waits to resolve, the next one first, and the battle.</summary>
    /// <param name="hint">Keys to light up on the table while the pointer is on a row, the card to show, and its place in the chase (0: none).</param>
    public static List<Control> Order(FowDuel d, Action<List<string>, FowSeen?, int> hint)
    {
        List<Control> all = [];
        if (d.Board is not { } b) return all;
        var stops = d.Plan is null ? d.Stops : [];
        for (var i = b.Chase.Count - 1; i >= 0; i--)
        {
            var (e, n, next) = (b.Chase[i], i + 1, i == b.Chase.Count - 1);
            List<string> all_ = [.. e.Aims, e.Card.Key];
            var words = Ui.Col(1, Ui.Text(e.Card.Name, null, 13, 700, true), Ui.Flow(0, Ui.Text((next ? "Next · " : "") + d.Seat(e.Controller) + " · ", Look.Muted, 12), FowParts.Symbols(e.What, Look.Muted, 12))).Grow();
            if (e.Shares.Count > 0)
                for (var s = 0; s < e.Targets.Count; s++)
                {
                    // The place stays, also when what it pointed at is gone.
                    var key = e.Targets[s];
                    var to = b.Field.Find(c => c.Key == key);
                    var name = key is "p0" or "p1" ? d.CardName(key) : to is null ? "Target Gone" : (d.Watching ? d.Seat(to.Controller) + " " : to.Controller == d.Me ? "Your " : "Opposing ") + to.Name;
                    words.AddChild(Ui.Row(5, Ui.Text($"{(s < e.Shares.Count ? e.Shares[s] : 0)}", Look.Red, 12, 700), Ui.Text(name, null, 12, 500, true).Grow()));
                }
            else if (e.Aims.Count > 0) words.AddChild(Ui.Row(5, Ui.Icon("swords", 11), Ui.Text(string.Join(", ", e.Aims.Select(k => d.CardName(k) is { Length: > 0 } c ? c : "Target Gone")), null, 12, 500, true).Grow()));
            var until = stops.Find(s => s.Kind == FowPass.Until.Entry && s.Index == i);
            // One pass is all it takes for the next one.
            var pass = until is null ? null : Ui.Button("Pass to #" + n, () => d.Begin(until), size: Step.Small).Do(x => x.TooltipText = until.Label);
            // A narrow rail has no room for it beside the words.
            if (pass is not null && App.It.Size.X < 1800) { pass.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin; words.AddChild(Ui.Pad(pass, 0, 4, 0, 0)); pass = null; }
            all.Add(new FowOrderRow(n, next) { Over = on => hint(on ? all_ : [], on ? e.Card : null, on ? n : 0) }.With(Ui.Row(12, words, pass)));
        }
        if (b.Battle is { Attacker: { } from } t)
            all.Add(new FowOrderRow(0, false) { Over = on => hint(on ? [.. new[] { from, t.Attacked, t.Blocker }.OfType<string>()] : [], null, 0) }.With(Ui.Col(1, Ui.Text(d.CardName(from), null, 13, 700, true),
                Ui.Text("Attacks " + d.CardName(t.Attacked) + (t.Blocker is null ? "" : " · Blocked by " + d.CardName(t.Blocker)), Look.Muted, 12, 500, true)).Grow()));
        return all;
    }

    /// <summary>Below a player's life: special decks that open, clues, weather and gems. Null when there is none.</summary>
    public static Control? Plate(FowSide s, Action<string> open)
    {
        var col = Ui.Col(5);
        foreach (var a in s.Areas) col.AddChild(Ui.Button($"{a.Title} · {a.Count}", () => open(a.Zone), size: Step.Small).Do(b => b.Disabled = a.Cards.Count == 0));
        var row = Ui.Flow(8);
        if (s.Clues > 0) row.AddChild(Ui.Text($"Clues {s.Clues}", Look.Muted, 11, 600));
        if (s.Weather is "rain" or "thunderstorm") row.AddChild(Ui.Text(s.Weather == "rain" ? "Rain" : "Storm", Look.Muted, 11, 600));
        foreach (var g in s.Gems.GroupBy(g => g)) row.AddChild(Ui.Row(3, FowSymbols.Icon(g.Key.ToString(), 14), Ui.Text(g.Count().ToString(), Look.Muted, 11, 600)));
        if (row.GetChildCount() > 0) col.AddChild(row); else row.Free();
        if (col.GetChildCount() > 0) return col;
        col.Free();
        return null;
    }

    /// <summary>What one card can do now, for its menu: a row for each.</summary>
    public static List<Control> Menu(FowDuel d, string key, List<FowOption> options, Action<FowOption> choose)
    {
        var card = d.Board?.Find(key);
        var data = d.Cards.Get(card?.Id);
        var price = data is null ? "" : data.Will != "" ? data.Will : data.Cost is null ? "" : $"{{{data.Cost}}}";
        List<Control> all = [];
        foreach (var o in options)
        {
            var info = FowWords.Marker(o, d.Board!.Hints, data?.Text ?? "");
            var play = o.Kind == "play" && price != "" && !o.Name.Contains('{');
            var name = FowSymbols.Text(o.Name, 13, o.Kind == "play" ? Look.OnGold : null, 600);
            var words = Ui.Col(1, play ? Ui.Row(8, name, FowParts.Symbols(price)) : name);
            if (info is { Title: not "Attack" })
            {
                if (info.Cost != "") words.AddChild(FowParts.Symbols(info.Cost, Look.Muted, 12));
                if (info.Detail != o.Name) words.AddChild(FowSymbols.Text(info.Detail, 12, Look.Muted));
            }
            all.Add(Ui.Item(words, () => choose(o), false, 34).Do(b => { if (o.Kind == "play") b.ThemeTypeVariation = "Primary"; }));
        }
        return all;
    }

    /// <summary>A card as it is now, for the side panel: what lies on it, its sides, facts and text.</summary>
    public static List<Control> Card(FowDuel d, FowSeen seen, FowCard? side, Action<FowCard> turn, int size)
    {
        List<Control> all = [];
        var card = d.Board?.Now(seen) ?? seen;
        if (d.Cards.Get(card.Id) is not { } live) return [Ui.Lines(card.Name, null, 15, 700)];
        var data = side ?? live;
        var front = d.Cards.FrontOf(live);
        List<FowCard> faces = [front, .. d.Cards.Backs(front.Id).Where(b => b.JRuler)];
        if (faces.Count > 1 && faces.Contains(live)) all.Add(Ui.Choice(faces.Select((f, i) => (f, i == 0 ? "Front" : faces.Count > 2 ? "J-Ruler " + i : "J-Ruler")), data, turn, true));
        if (data == live && card.Marks.ToList() is { Count: > 0 } marks) all.Add(Ui.Col(2, [Ui.Caps("Counters", Look.Gold), .. marks.Select(m => (Node)Ui.Row(5, Ui.Text(m.Name, null, 12, 500, true).Grow(), Ui.Text("× " + m.Count, Look.Gold2, 12, 700)))]));
        all.Add(Ui.Lines(data.Name, null, 15, 700));
        all.Add(new FowTypeLine(data));
        var facts = Ui.Flow(10);
        void Fact(string name, string value) => facts.AddChild(Ui.Row(5, Ui.Caps(name), Ui.Text(value, null, 13, 700)));
        if (data.Def is not null) { Fact("ATK", data == live && card.Key != "" ? card.Atk.ToString() : data.Atk ?? "0"); Fact("DEF", data == live && card.Key != "" ? (card.Def - card.Damage).ToString() : data.Def); }
        if (facts.GetChildCount() > 0) all.Add(facts); else facts.Free();
        if (data.Text != "") all.Add(FowSymbols.Text(data.Text, size));
        return all;
    }

    /// <summary>Cards of the hand that a question shows openly to this player alone. Empty when it asks nothing of the kind.</summary>
    public static List<(FowOption Option, FowSeen Card)> Secret(FowDuel d)
    {
        if (d.Board is not { Choices.Count: > 0 } b || d.Kind != "cards" || d.Watching) return [];
        var legal = d.Options.Where(o => o.Kind == "card").Select(o => (o, b.Choices.Find(c => c.Key == o.Target) ?? b.Of(d.Me).Hand.Find(c => c.Key == o.Target)!)).Where(x => x.Item2 is not null).ToList();
        return legal.Any(x => b.Choices.Contains(x.Item2)) ? legal : [];
    }

    /// <summary>How the cards of a pile can be sorted and grouped: a name, the order, and the title of a group.</summary>
    public static List<(string Id, string Name, Func<FowSeen, IComparable> Of, Func<FowSeen, string>? Title)> Sorts(FowCatalog cards)
    {
        int Cost(FowSeen c) => cards.Get(c.Id)?.CostOr(99) ?? 99;
        string Type(FowSeen c) => FowFilters.KindOf(cards.Get(c.Id));
        string Colour(FowSeen c) => cards.Get(c.Id)?.Attribute is { Length: > 0 } a ? string.Join(" / ", FowFilters.Attributes.Where(x => a.Contains(x.Id)).Select(x => x.Name)) : "None";
        return [("name", "Name", c => c.Name, null), ("cost", "Cost", c => Cost(c), c => Cost(c) == 99 ? "Cost -" : "Cost " + Cost(c)), ("type", "Type", Type, Type), ("attribute", "Attribute", Colour, Colour)];
    }
}

/// <summary>A row of the resolution order: its number in a small diamond, gold for the next one. Row 0 is the battle.</summary>
public partial class FowOrderRow : MarginContainer
{
    readonly int _n;
    readonly bool _next;
    bool _on;
    public Action<bool>? Over;
    public FowOrderRow() { }
    public FowOrderRow(int n, bool next)
    {
        (_n, _next) = (n, next);
        MouseFilter = MouseFilterEnum.Pass;
        AddThemeConstantOverride("margin_left", 46); AddThemeConstantOverride("margin_right", 12); AddThemeConstantOverride("margin_top", 9); AddThemeConstantOverride("margin_bottom", 9);
        MouseEntered += () => { _on = true; QueueRedraw(); Over?.Invoke(true); };
        MouseExited += () => { if (new Rect2(Vector2.Zero, Size).HasPoint(GetLocalMousePosition())) return; _on = false; QueueRedraw(); Over?.Invoke(false); };
        TreeExiting += () => { if (_on) Over?.Invoke(false); };
    }
    public override void _Draw()
    {
        if (_next || _on) { DrawRect(new(Vector2.Zero, Size), Look.Wash); DrawRect(new(0, 0, 3, Size.Y), Look.Gold); }
        DrawRect(new(0, Size.Y - 1, Size.X, 1), Look.Line);
        var c = new Vector2(24, Size.Y / 2);
        if (_n == 0) { DrawTextureRect(Look.Icon("swords", 16), new(c - new Vector2(8, 8), new(16, 16)), false, Look.Gold); return; }
        Vector2[] d = [c + new Vector2(0, -12), c + new Vector2(12, 0), c + new Vector2(0, 12), c + new Vector2(-12, 0)];
        if (_next) DrawColoredPolygon(d, Look.Gold); else DrawPolyline([.. d, d[0]], Look.Edge, 1, true);
        DrawString(Look.Sans(800), c + new Vector2(-12, 4), _n.ToString(), HorizontalAlignment.Center, 24, 10, _next ? Look.OnGold : Look.Gold);
    }
}

/// <summary>A card's type with its attribute, cost and divinity: these stand at the right of the last line of words, or below when they don't fit there.</summary>
public partial class FowTypeLine : Container
{
    readonly Label _type = null!;
    readonly HBoxContainer _facts = null!;
    public FowTypeLine() { }
    public FowTypeLine(FowCard c)
    {
        _type = Ui.Lines(c.Race == "" ? c.Type : $"{c.Type} · {c.Race}", Look.Muted, 12);
        _facts = Ui.Row(5);
        foreach (var (id, _) in FowFilters.Attributes) if (c.Attribute.Contains(id)) _facts.AddChild(FowSymbols.Icon(id));
        if (c.Will != "" || c.Cost is not null) { _facts.AddChild(Ui.Caps("Cost")); _facts.AddChild(FowParts.Cost(c)); }
        if (c.Divinity is not null) { _facts.AddChild(Ui.Caps("Divinity")); _facts.AddChild(Ui.Text(c.Divinity, null, 13, 700)); }
        this.With(_type, _facts);
    }
    public override Vector2 _GetMinimumSize() => new(0, CustomMinimumSize.Y);
    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren || _type is null) return;
        var facts = _facts.GetCombinedMinimumSize();
        var wide = _type.GetThemeFont("font").GetStringSize(_type.Text, fontSize: _type.GetThemeFontSize("font_size")).X;
        // Words that need two lines leave the room beside the facts free.
        var beside = facts.X == 0 || Size.X - facts.X - 10 >= Math.Min(wide + 2, 96);
        _type.Size = new(beside && facts.X > 0 ? Size.X - facts.X - 10 : Size.X, 0);
        var words = Math.Max(_type.GetLineCount(), 1) * (_type.GetLineHeight() + _type.GetThemeConstant("line_spacing"));
        _type.Position = new(0, beside ? Math.Max(0, (facts.Y - words) / 2) : 0);
        _facts.Size = facts;
        _facts.Position = beside ? new(Size.X - facts.X, Math.Max(0, (words - facts.Y) / 2)) : new(0, words + 4);
        var high = beside ? Math.Max(words, facts.Y) : words + 4 + facts.Y;
        if (Math.Abs(CustomMinimumSize.Y - high) > .5f) CustomMinimumSize = new(0, high);
    }
}
