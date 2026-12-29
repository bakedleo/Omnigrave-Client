using Godot;

namespace Omnigrave.Screens;

/// <summary>Lobbies, live duels and invitations.</summary>
public partial class PlayRooms : Screen
{
    public override void Build() => AddChild(Ui.Pad(Ui.Panel("Play", new Control()), 16, 6, 16, 16).Fill());
}
