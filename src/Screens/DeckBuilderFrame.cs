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

    public DeckFrame() { }
    public DeckFrame(DeckEditor editor, IBuilderPart part) : base(editor.Game)
    {
        (Editor, _part) = (editor, part);
        var small = App.Phone;
        _name = Ui.Input("Deck Name", editor.Deck.Name, editor.SetName).Wide(120);
        _name.MaxLength = 60;
        _name.TextSubmitted += _ => _name.ReleaseFocus();
        _format = Formats();
        var x = App.Upright ? 16 : 14;
        var head = Ui.Flow(8, _name, _format);
        _undo = Ui.Button("Undo", Editor.Undo, size: small ? Step.Small : Step.Normal);
        _redo = Ui.Button("Redo", Editor.Redo, size: small ? Step.Small : Step.Normal);
        var size = small ? Step.Small : Step.Normal;
        _saved.HorizontalAlignment = HorizontalAlignment.Right;
        _saved.Grow();
        var foot = Ui.Flow(6, Ui.Row(2, Ui.Button("Import", () => DeckText.Import(_part.Placeholder, _part.Endings, _part.Read, _part.Read), size: size), Ui.Button("Export", () => DeckText.Export(Editor.Deck.Name, _part.Write()), size: size),
            AiDecks.On(Game) ? Ui.Button("Claude", () => AiDecks.Open(Game, Editor.Deck.Format, d => Route.Go($"/{Game}/deck/{d["id"].Str}")), size: size) : null), Ui.Row(2, _undo, _redo), _saved);
        _wrongScroll = Ui.Scroll(_problems);
        _wrongScroll.SizeFlagsVertical = SizeFlags.Fill;
        _wrong.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Red.A(.1f), null, x, 8));
        _problems.MinimumSizeChanged += FitProblems;
        _deck.With(Ui.Pad(head, x, 10, x, 10), Ui.Line(), _body, _wrong.With(_wrongScroll), Ui.Line(), Ui.Pad(foot, x, 10, x, 10));
        var back = Ui.Button("Decks", () => { DeckBuilder.Close(Game); Route.Go($"/{Game}/decks"); }, "prev", size: Step.Small);
        var panel = CardUi.Panel("", _deck, [back], _state);
        var beside = Aside || !App.Phone && App.It.Size.X >= 720;
        _panels = new CardPanels($"{Game}.layout.deck", ("card", Aside ? CardPanel : null, 1), ("cards", ListPanel, 2), ("deck", panel, 2));
        if (beside) AddChild(_panels);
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

    /// <summary>The deck's cards: fills the panel between name and problems and scrolls by itself.</summary>
    public void SetDeck(Control deck) => _body.Clear().AddChild(deck.Grow(true));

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
            _state.AddChild(wrong.Count > 0 ? Ui.Chip("Not Legal", Ui.Tone.Bad) : Ui.Chip("Legal", Ui.Tone.Good));
        }
        foreach (var p in wrong) _problems.AddChild(Ui.Lines(p["text"].Str, Look.Red2, 12, 600));
        _wrong.Visible = wrong.Count > 0;
        FitProblems();
    }
    void FitProblems() => _wrongScroll.CustomMinimumSize = new(0, Math.Min(_problems.GetCombinedMinimumSize().Y, App.Phone ? 60 : 114));

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } k || App.Covered || !k.CtrlPressed && !k.MetaPressed || !IsVisibleInTree()) return;
        if (k.Keycode == Godot.Key.Z && !k.ShiftPressed) Editor.Undo(); else if (k.Keycode == Godot.Key.Y || k.Keycode == Godot.Key.Z) Editor.Redo(); else return;
        GetViewport().SetInputAsHandled();
    }
}
