using Godot;

namespace Omnigrave.Screens;

/// <summary>Settings: this device and the account.</summary>
public partial class Account : Screen
{
    public override void Build() => AddChild(Ui.Pad(Ui.Panel("Settings", new Control()), 16, 6, 16, 16).Fill());
}
