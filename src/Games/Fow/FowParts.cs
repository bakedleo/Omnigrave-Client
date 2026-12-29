using Godot;

namespace Omnigrave.Games.Fow;

/// <summary>Small parts that only this game's screens use.</summary>
static class FowParts
{
    /// <summary>A framed word that can be pressed, such as a filter that is on or off.</summary>
    public static Button Chip(string text, bool on, Action press, string? symbol = null)
    {
        var b = new Button { Text = text, ToggleMode = on, ButtonPressed = on, ThemeTypeVariation = "Choice", CustomMinimumSize = new(0, App.Touch ? 36 : 28), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        if (symbol is not null && FowSymbols.Picture(symbol) is { } picture)
        {
            b.Icon = picture; b.ExpandIcon = false;
            b.AddThemeConstantOverride("icon_max_width", 17);
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" }) b.AddThemeColorOverride($"icon_{state}_color", Colors.White);
        }
        b.AddThemeStyleboxOverride("normal", LookTheme.Flat(Look.Bg2, Look.Line, 8));
        b.AddThemeStyleboxOverride("hover", LookTheme.Flat(Look.Bg2, Look.Gold, 8));
        foreach (var state in new[] { "pressed", "hover_pressed" }) b.AddThemeStyleboxOverride(state, LookTheme.Pad(new ChipOn(), 8));
        // The screen decides what is on; a press only asks.
        b.Pressed += press;
        return b;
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

/// <summary>A chip that is on: washed in gold, framed, with a folded corner.</summary>
public partial class ChipOn : StyleBox
{
    public override void _Draw(Rid on, Rect2 r)
    {
        Brush.Fill(on, r, Look.Bg2);
        Brush.Fill(on, r, Look.Wash);
        Brush.Frame(on, r, Look.Gold);
        Brush.Corner(on, r, 6, Look.Gold);
    }
}
