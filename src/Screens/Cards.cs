using Godot;

namespace Omnigrave.Screens;

/// <summary>The card library of a game.</summary>
public partial class Cards : Screen
{
    public override void Build() => AddChild(Ui.Pad(Ui.Panel("Cards", new Control()), 16, 6, 16, 16).Fill());
}
