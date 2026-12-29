using Godot;

namespace Omnigrave.Screens;

/// <summary>A player's page. Parts[0] is the name; without it, one's own.</summary>
public partial class Profile : Screen
{
    public override void Build() => AddChild(Ui.Pad(Ui.Panel("Profile", new Control()), 16, 6, 16, 16).Fill());
}
