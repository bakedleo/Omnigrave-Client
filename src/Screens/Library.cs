using Godot;

namespace Omnigrave.Screens;

/// <summary>All games.</summary>
public partial class Library : Screen
{
    public override Behind Stage => Behind.Open;
    public override void Build()
    {
        var list = Ui.Col(0);
        foreach (var g in Session.Games) { var id = g["id"].Str; list.AddChild(Ui.Item(Ui.Row(12, Shell.GameMark(id, 36), Ui.Text(g["name"].Str, null, 14, 600)), () => Route.Go($"/{id}/home"), height: 60)); }
        AddChild(Ui.Pad(Ui.Panel("Games", list), 16, 6, 16, 16).Fill());
    }
}
