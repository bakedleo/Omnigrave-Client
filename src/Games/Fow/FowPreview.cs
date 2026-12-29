using Godot;

namespace Omnigrave.Games.Fow;

/// <summary>What stands under the picture of a card: its buttons, sides, facts, text and printings.</summary>
static class FowPreview
{
    /// <param name="pick">Another side or printing was chosen.</param>
    /// <param name="showSet">The set was pressed: show its cards.</param>
    public static List<Control> Lines(FowCatalog cards, FowCard card, Action<FowCard> pick, Action<string>? showSet = null, IEnumerable<Button>? actions = null)
    {
        List<Control> all = [];
        if (actions?.ToArray() is { Length: > 0 } acts) all.Add(Ui.Flow(8, acts));
        var front = cards.FrontOf(card);
        FowCard[] sides = [front, .. cards.Backs(front.Id)];
        if (sides.Length > 1)
            all.Add(Ui.Flow(4, [.. sides.Select((s, i) => FowParts.Press(i == 0 ? "Front" : s.JRuler ? "J: " + s.Name : sides.Length > 2 ? s.Name : "Back", s == card, () => pick(s)))]));

        all.Add(Ui.Lines(card.Name, null, 16, 700));
        all.Add(Ui.Lines(card.Race == "" ? card.Type : $"{card.Type} · {card.Race}", Look.Muted));
        if (card.Set != "" && showSet is not null) all.Add(FowParts.Press(card.Set, false, () => showSet(card.Set)).Do(b => b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin));

        var facts = Ui.Flow(6);
        foreach (var (id, name) in FowFilters.Attributes) if (card.Attribute.Contains(id)) facts.AddChild(FowParts.Fact(null, Ui.Row(5, FowSymbols.Icon(id), Ui.Text(name, null, 12, 600))));
        if (card.Will != "" || card.Cost is not null) facts.AddChild(FowParts.Fact("Cost", FowParts.Cost(card)));
        foreach (var (name, value) in new[] { ("ATK", card.Atk), ("DEF", card.Def), ("Divinity", card.Divinity) }) if (value is not null) facts.AddChild(FowParts.Fact(name, Ui.Text(value, null, 13, 700)));
        if (!cards.Scripted.Contains(card.Id)) facts.AddChild(Ui.Chip("No Script", Ui.Tone.Bad));
        all.Add(facts);

        if (card.Text != "") all.Add(FowSymbols.Text(card.Text, selects: true));

        // Versions that play differently list only their own printings; a ruler lists all.
        var prints = cards.Printings(card.Script);
        var mine = cards.Versions(card.Script) is { Count: > 1 } versions && !front.Ruler ? versions.FirstOrDefault(v => v.Contains(card)) : null;
        all.Add(Ui.Flow(6, [.. prints.Where(p => mine is null || mine.Contains(p)).Select(p => FowParts.Press(p.Rarity == "" ? p.Id : $"{p.Id} {p.Rarity}", p == card, () => pick(p)))]));
        return all;
    }
}
