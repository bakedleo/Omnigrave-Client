using Godot;

namespace Omnigrave.Screens;

/// <summary>One lobby before its duel. Parts[0] is the room.</summary>
public partial class Lobby : Screen
{
    public override void Build() => AddChild(Ui.Pad(Ui.Panel("Lobby", new Control()), 16, 6, 16, 16).Fill());
}
