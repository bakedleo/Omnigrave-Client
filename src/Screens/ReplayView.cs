using Godot;

namespace Omnigrave.Screens;

/// <summary>Plays a kept duel on the table. Parts[0] is its id.</summary>
public partial class ReplayView : Screen
{
    public override void Build() => AddChild(Ui.Pad(Ui.Panel("Replay", new Control()), 16, 6, 16, 16).Fill());
}
