using Godot;

namespace Omnigrave.Screens;

/// <summary>
/// The frame of a deck builder: the picked card, the cards to choose from, and the deck. A game fills the first two as in the library and the
/// deck with <see cref="SetDeck"/>. Name, format, checks, import, export, undo and saving are the same in every game.
/// </summary>
public partial class DeckFrame : CardFrame
{
    public DeckEditor Editor { get; } = null!;
    readonly IBuilderPart _part = null!;
    readonly CardPanels _panels = null!;
    readonly VBoxContainer _deck = Ui.Col(0), _problems = Ui.Col(4);
    readonly MarginContainer _body = new() { SizeFlagsVertical = SizeFlags.ExpandFill };
    readonly PanelContainer _wrong = new();
    readonly ScrollContainer _wrongScroll = null!;
    readonly HBoxContainer _state = Ui.Row(6);
    readonly LineEdit _name = null!;
    readonly Button _undo = null!, _redo = null!;
    readonly Label _saved = Ui.Text("", Look.Muted, 12, 600);
    readonly Control? _format;
    Action<string> _showFormat = _ => { };
    static readonly Dictionary<string, string> Shown = [];

    /// <summary>A phone on its side: everything around the cards goes into one row above them.</summary>
    static bool Low => App.Phone && !App.Upright;

    public DeckFrame() { }
    public DeckFrame(DeckEditor editor, IBuilderPart part) : base(editor.Game, Low)
    {
        (Editor, _part) = (editor, part);
        var small = App.Phone;
        _name = Ui.Input("Deck Name", editor.Deck.Name, editor.SetName).Wide(120);
        _name.MaxLength = 60;
        _name.TextSubmitted += _ => _name.ReleaseFocus();
        _format = Formats();
        var x = App.Upright ? 16 : 14;
        Control head = App.Upright ? Ui.Row(8, _name, _format) : Ui.Col(7, _name, _format);
        _undo = Ui.Button("Undo", Editor.Undo, size: small ? Step.Small : Step.Normal);
        _redo = Ui.Button("Redo", Editor.Redo, size: small ? Step.Small : Step.Normal);
        var size = small ? Step.Small : Step.Normal;
        _saved.HorizontalAlignment = HorizontalAlignment.Right;
        _saved.Grow();
        var foot = Ui.Flow(6, Ui.Row(2, Ui.Button("Import", () => DeckText.Import(_part.Placeholder, _part.Endings, _part.Read, _part.Read), size: size), Ui.Button("Export", () => DeckText.Export(Editor.Deck.Name, _part.Write()), size: size),
            AiDecks.On(Game) ? Ui.Button("Claude", Claude, size: size) : null), Ui.Row(2, _undo, _redo), _saved);
        _wrongScroll = Ui.Scroll(_problems);
        _wrongScroll.SizeFlagsVertical = SizeFlags.Fill;
        _wrong.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Red.A(.1f), null, x, 8));
        _problems.MinimumSizeChanged += FitProblems;
        if (Low) { foot.QueueFree(); head.QueueFree(); _deck.With(_body, _wrong.With(_wrongScroll)); }
        else _deck.With(Ui.Pad(head, x, 10, x, 10), Ui.Line(), _body, _wrong.With(_wrongScroll), Ui.Line(), Ui.Pad(foot, x, 10, x, 10));
        var back = Ui.Button("Decks", () => { DeckBuilder.Close(Game); Route.Go($"/{Game}/decks"); }, "prev", size: Step.Small);
        var panel = Low ? Ui.Panel(null, _deck) : CardUi.Panel("", _deck, [back], _state);
        var wide = part.Widths;
        var beside = Aside || !App.Upright && App.It.Size.X >= 720;
        _panels = new CardPanels($"{Game}.layout.deck", ("card", Aside ? CardPanel : null, wide.Card), ("cards", ListPanel, wide.Cards), ("deck", panel, wide.Deck));
        if (beside) AddChild(Low ? Ui.Col(6, LowRow(back), _panels) : _panels);
        else
        {
            var on = Shown.GetValueOrDefault(Tab, editor.Deck.Id == "" && editor.Deck.Zones.Cards == 0 ? "cards" : "deck");
            _panels.One = on;
            AddChild(Ui.Col(6, Ui.Pad(Ui.Choice([("deck", "Deck"), ("cards", "Cards")], on, Pick, true), App.Upright ? 14 : 0, 0), _panels));
        }
        Editor.Changed += Changed;
        Editor.Noted += Noted;
        TreeExiting += () => { Editor.Changed -= Changed; Editor.Noted -= Noted; };
        Noted();
    }
    string Tab => Game + Editor.Deck.Id;

    void Pick(string panel) { Shown[Tab] = panel; _panels.One = panel; }
    void Claude() => AiDecks.Open(Game, Editor.Deck.Format, _ => { });

    // ---- the one row of a low screen ----
    HBoxContainer LowRow(Button back)
    {
        Button more = null!;
        more = Ui.IconButton("chev", "Options", () => App.Menu(more, Ui.Col(0, App.MenuItem("Import", () => DeckText.Import(_part.Placeholder, _part.Endings, _part.Read, _part.Read), "up"),
            App.MenuItem("Export", () => DeckText.Export(Editor.Deck.Name, _part.Write()), "down"), AiDecks.On(Game) ? App.MenuItem("Claude", Claude, "sparkle") : null), true, 180));
        back.Text = ""; back.TooltipText = back.AccessibilityName = "Decks"; back.CustomMinimumSize = more.CustomMinimumSize;
        foreach (var b in new[] { _undo, _redo }) { b.Text = ""; b.CustomMinimumSize = more.CustomMinimumSize; b.IconAlignment = HorizontalAlignment.Center; }
        _undo.Icon = Look.Icon("undo", 16); _undo.TooltipText = "Undo"; var turned = Look.Icon("undo", 16).GetImage(); turned.FlipX(); var redo = ImageTexture.CreateFromImage(turned); redo.SetSizeOverride(new(16, 16)); _redo.Icon = redo; _redo.TooltipText = "Redo";
        _name.GetParent()?.RemoveChild(_name); _format?.GetParent()?.RemoveChild(_format);
        foreach (var c in new Control[] { _undo, _redo, _saved }) c.GetParent()?.RemoveChild(c);
        _saved.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; _saved.ClipText = false;
        return Ui.Row(6, back, _name, _format, _state, _saved, _undo, _redo, more);
    }

    /// <summary>The deck's cards: fills the panel between name and problems and scrolls by itself.</summary>
    public void SetDeck(Control deck) => _body.Clear().With(deck.Grow(true), new DragScroll(deck));

    Control? Formats()
    {
        var all = Editor.Formats.Select(f => (f["id"].Str, f["name"].Str)).ToList();
        if (all.Count < 2) return null;
        if (all.Count > 3)
        {
            var s = Ui.Select(all, Editor.Deck.Format, Editor.SetFormat).Wide(120);
            _showFormat = id => s.Select(all.FindIndex(f => f.Item1 == id));
            return s;
        }
        var held = new MarginContainer();
        _showFormat = id => held.Clear().AddChild(Ui.Choice(all, id, Editor.SetFormat));
        _showFormat(Editor.Deck.Format);
        return held;
    }

    string _was = "";
    void Changed()
    {
        if (_name.Text != Editor.Deck.Name && !_name.HasFocus()) _name.Text = Editor.Deck.Name;
        if (_was == Editor.Deck.Format) return;
        _was = Editor.Deck.Format;
        // A choice that was just pressed can't be rebuilt under the finger.
        Callable.From(() => { if (IsInstanceValid(this) && IsInsideTree()) _showFormat(_was); }).CallDeferred();
    }

    string _said = "?";
    void Noted()
    {
        _undo.Disabled = !Editor.CanUndo;
        _redo.Disabled = !Editor.CanRedo;
        _saved.Text = Editor.Status switch { DeckEditor.Kept.Saved => Editor.Deck.Id == "" ? "" : "Saved", DeckEditor.Kept.Saving => "Saving", DeckEditor.Kept.Unsaved => "Unsaved", _ => "Not Saved" };
        _saved.AddThemeColorOverride("font_color", Editor.Status == DeckEditor.Kept.Failed ? Look.Red2 : Look.Muted);
        _saved.TooltipText = Editor.Failure;
        var c = Editor.Check;
        if (c.Raw == _said) return;
        _said = c.Raw;
        _state.Clear();
        _problems.Clear();
        var wrong = c["problems"];
        if (!c.None)
        {
            if (c["unscripted"].Count is > 0 and var n) _state.AddChild(Ui.Chip($"No Script: {n}", Ui.Tone.Bad));
            if (Low && wrong.Count > 0) _state.AddChild(Ui.Button("Not Legal", Why, size: Step.Small).Do(b => { foreach (var s in new[] { "normal", "hover", "pressed" }) b.AddThemeStyleboxOverride(s, LookTheme.Flat(Look.Red.A(.12f), Look.Red.A(.5f), 8, 1)); b.AddThemeColorOverride("font_color", Look.Red2); }));
            else _state.AddChild(wrong.Count > 0 ? Ui.Chip("Not Legal", Ui.Tone.Bad) : Ui.Chip("Legal", Ui.Tone.Good));
        }
        foreach (var p in wrong) _problems.AddChild(_part.Problem(p["text"].Str));
        _wrong.Visible = wrong.Count > 0 && !Low;
        FitProblems();
    }
    void Why()
    {
        var col = Ui.Col(6);
        foreach (var p in Editor.Check["problems"]) col.AddChild(_part.Problem(p["text"].Str));
        App.Dialog("Not Legal", Ui.Pad(Ui.Scroll(col).High(Math.Min(App.Clear.Size.Y - 120, 24 * Editor.Check["problems"].Count + 8)), 16, 10, 16, 14), 420);
    }
    void FitProblems() => _wrongScroll.CustomMinimumSize = new(0, Math.Min(_problems.GetCombinedMinimumSize().Y, App.Phone ? 60 : 114));

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } k || App.Covered || !k.CtrlPressed && !k.MetaPressed || !IsVisibleInTree()) return;
        if (k.Keycode == Godot.Key.Z && !k.ShiftPressed) Editor.Undo(); else if (k.Keycode == Godot.Key.Y || k.Keycode == Godot.Key.Z) Editor.Redo(); else return;
        GetViewport().SetInputAsHandled();
    }
}

/// <summary>While a card is dragged near the top or the bottom of a list in `inside`, the list comes along.</summary>
partial class DragScroll(Control inside) : Node
{
    readonly Control _inside = inside;
    Vector2 _at;
    float _way;
    public DragScroll() : this(null!) { }
    public override void _Input(InputEvent e) { if (e is InputEventMouse m) _at = m.Position; }
    public override void _Process(double delta)
    {
        if (!GetViewport().GuiIsDragging()) { _way = 0; return; }
        if (_inside.FindChildren("*", nameof(ScrollContainer), true, false).Prepend(_inside).OfType<ScrollContainer>().FirstOrDefault(s => s.IsVisibleInTree() && s.GetGlobalRect().Grow(24).HasPoint(_at)) is not { } page) return;
        var r = page.GetGlobalRect();
        _way += (_at.Y < r.Position.Y + 48 ? -600 : _at.Y > r.End.Y - 48 ? 600 : 0) * (float)delta;
        if (Math.Abs(_way) < 1) return;
        page.ScrollVertical += (int)_way; _way -= (int)_way;
        // The pointer rests while another place comes under it.
        GetViewport().PushInput(new InputEventMouseMotion { Position = _at, GlobalPosition = _at, ButtonMask = MouseButtonMask.Left }, true);
    }
}
