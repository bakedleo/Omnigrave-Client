using Godot;

namespace Omnigrave.Screens;

/// <summary>Friends, chat and invitations: a drawer at the right that any screen can open.</summary>
public static class Friends
{
    /// <summary>The title bar's button.</summary>
    public static Button Button(bool small) => Ui.Button(small ? "0" : "Friends  0", () => App.Say("No friends yet"), "friends", kind: "Glass").Do(b => b.TooltipText = "Friends and Invites");
}
