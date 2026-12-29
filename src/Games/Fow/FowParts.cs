using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Games.Fow;

/// <summary>Small parts that only this game's screens use.</summary>
static class FowParts
{
    /// <summary>A chip that asks for something. The screen decides what is on.</summary>
    public static Button Press(string text, bool on, Action press) { var b = CardUi.Chip(text, on, _ => { }); b.Toggled += _ => { b.SetPressedNoSignal(on); press(); }; return b; }

    /// <summary>A symbol beside the words of a button.</summary>
    public static void SmallIcon(Button b) => b.AddThemeConstantOverride("icon_max_width", 17);

    /// <summary>The costs to look for. A press on the one that is on lets go of it.</summary>
    public static Control Costs(string now, Action<string> pick)
    {
        var seg = Ui.Choice(FowFilters.Costs.Select(c => (c, c)), now, c => pick(c == now ? "" : c));
        foreach (var b in seg.FindChildren("*", "Button", true, false).OfType<Button>())
        {
            var cost = b.Text;
            b.ButtonGroup.AllowUnpress = true;
            if (FowSymbols.Picture(cost) is not { } t) continue;
            b.Text = ""; b.Icon = t; b.TooltipText = "Cost " + cost;
            SmallIcon(b);
            foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" }) b.AddThemeColorOverride($"icon_{s}_color", Colors.White);
        }
        return seg;
    }

    /// <summary>A fact of a card: a small word and what it says.</summary>
    public static Control Fact(string? name, Control value)
    {
        var p = new PanelContainer { CustomMinimumSize = new(0, 24), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Bg2, Look.Line, 8, 2));
        return p.With(Ui.Row(6, name is null ? null : Ui.Caps(name), value));
    }

    /// <summary>A row of numbers and symbols, such as a cost.</summary>
    public static Control Cost(FowCard c, float size = 17)
    {
        var row = Ui.Row(1);
        foreach (var (text, picture) in FowSymbols.Split(c.Will != "" ? c.Will : $"{{{c.Cost}}}")) row.AddChild(picture is null ? Ui.Text(text, null, 13, 700) : FowSymbols.Icon(text, size));
        return row;
    }
}
