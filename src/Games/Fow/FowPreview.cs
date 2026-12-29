using Godot;

namespace Omnigrave.Games.Fow;

/// <summary>One card in full: its picture, sides, facts, text and printings.</summary>
public partial class FowPreview : VBoxContainer
{
    readonly FowCatalog _cards = null!;
    /// <summary>Another side or printing was chosen.</summary>
    public Action<FowCard> Pick = _ => { };
    /// <summary>The set was pressed: show its cards.</summary>
    public Action<string>? PickSet;
    /// <summary>Shows the picture large.</summary>
    public Action<FowCard> Zoom = _ => { };
    /// <summary>Buttons under the picture, such as Add to Main Deck.</summary>
    public Func<FowCard, IEnumerable<Button>>? Actions;

    public FowPreview() { }
    public FowPreview(FowCatalog cards) { _cards = cards; AddThemeConstantOverride("separation", 8); this.Grow(); }

    public void Show(FowCard? card)
    {
        this.Clear();
        if (card is null) return;
        var picture = new Tall { MouseDefaultCursorShape = card.Image == "" ? CursorShape.Arrow : CursorShape.PointingHand, Press = card.Image == "" ? null : () => Zoom(card) };
        AddChild(picture.With((card.Image == "" ? new CardArt(FowFaces.Back) : Ui.Card("fow", card.Image, "full")).Fill()));

        if (Actions?.Invoke(card).ToArray() is { Length: > 0 } acts) AddChild(Ui.Flow(8, acts));
        var front = _cards.FrontOf(card);
        FowCard[] sides = [front, .. _cards.Backs(front.Id)];
        if (sides.Length > 1)
            AddChild(Ui.Flow(4, [.. sides.Select((s, i) => FowParts.Chip(i == 0 ? "Front" : s.JRuler ? "J: " + s.Name : sides.Length > 2 ? s.Name : "Back", s == card, () => Pick(s)))]));

        AddChild(Ui.Lines(card.Name, null, 16, 700));
        AddChild(Ui.Lines(card.Race == "" ? card.Type : $"{card.Type} · {card.Race}", Look.Muted));
        if (card.Set != "" && PickSet is not null) AddChild(FowParts.Chip(card.Set, false, () => PickSet(card.Set)).Do(b => b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin));

        var facts = Ui.Flow(6);
        foreach (var (id, name) in FowFilters.Attributes) if (card.Attribute.Contains(id)) facts.AddChild(FowParts.Fact(null, Ui.Row(5, FowSymbols.Icon(id), Ui.Text(name, null, 12, 600))));
        if (card.Will != "" || card.Cost is not null) facts.AddChild(FowParts.Fact("Cost", FowParts.Cost(card)));
        foreach (var (name, value) in new[] { ("ATK", card.Atk), ("DEF", card.Def), ("Divinity", card.Divinity) }) if (value is not null) facts.AddChild(FowParts.Fact(name, Ui.Text(value, null, 13, 700)));
        if (!_cards.Scripted.Contains(card.Id)) facts.AddChild(Ui.Chip("No Script", Ui.Tone.Bad));
        AddChild(facts);

        if (card.Text != "") AddChild(FowSymbols.Text(card.Text, selects: true));

        // Versions that play differently list only their own printings; a ruler lists all.
        var all = _cards.Printings(card.Script);
        var mine = _cards.Versions(card.Script) is { Count: > 1 } versions && !front.Ruler ? versions.FirstOrDefault(v => v.Contains(card)) : null;
        AddChild(Ui.Flow(6, [.. all.Where(p => mine is null || mine.Contains(p)).Select(p => FowParts.Chip(p.Rarity == "" ? p.Id : $"{p.Id} {p.Rarity}", p == card, () => Pick(p)))]));
        if (card.Image != "") AddChild(Ui.Button("Zoom", () => Zoom(card), "zoom", size: Step.Small).Do(b => b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin));
    }

    /// <summary>Keeps a card's shape at the full width.</summary>
    partial class Tall : Control
    {
        public Action? Press;
        Vector2 _down;
        public Tall() { MouseFilter = MouseFilterEnum.Pass; SizeFlagsHorizontal = SizeFlags.ExpandFill; Resized += () => { var h = Math.Min(Size.X, 460) * 670 / 480; if (Math.Abs(CustomMinimumSize.Y - h) > .5f) CustomMinimumSize = new(0, h); }; }
        public override void _GuiInput(InputEvent e)
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } b) return;
            if (b.Pressed) _down = b.GlobalPosition; else if (_down.DistanceTo(b.GlobalPosition) < 8) Press?.Invoke();
        }
    }
}
