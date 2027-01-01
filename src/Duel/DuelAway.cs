using Godot;

namespace Omnigrave.Duel;

/// <summary>
/// The other player has lost the connection: the time until the win may be claimed, then the button for it. Between two games with a turn timer,
/// also the time until the next one starts by itself. It stands in the title bar, and over the table where there is none.
/// </summary>
public partial class DuelAway : HBoxContainer
{
    readonly DuelScreen? _duel;
    string _shown = "";
    bool _asked;

    public DuelAway() { }
    public DuelAway(DuelScreen duel) { _duel = duel; Visible = false; Alignment = AlignmentMode.Center; AddThemeConstantOverride("separation", 6); }

    static string Minutes(double s) => $"{(int)Math.Ceiling(s) / 60}:{(int)Math.Ceiling(s) % 60:00}";

    public override void _Process(double delta)
    {
        if (_duel is null || !IsInstanceValid(_duel)) return;
        var now = DuelScreen.Seconds;
        var side = _duel.SideUntil is { } until ? Math.Max(0, until - now) : (double?)null;
        var claim = _duel.ClaimAt is { } at ? Math.Max(0, at - now) : (double?)null;
        var text = $"{(side is { } s ? "Next Game " + Minutes(s) : "")}|{(claim is { } c ? c > 0 ? "Away " + Minutes(c) : "Claim Win" : "")}";
        if (text == _shown) return;
        _shown = text;
        this.Clear();
        Visible = text != "|";
        if (side is { } left) AddChild(Solid(Ui.Chip("Next Game " + Minutes(left), left < 30 ? Ui.Tone.Bad : Ui.Tone.Plain)));
        if (claim > 0) AddChild(Solid(Ui.Chip("Away " + Minutes(claim.Value))));
        else if (claim is not null) AddChild(Ui.Button("Claim Win", Claim, primary: true));
    }

    /// <summary>Over the table its ground lets nothing through.</summary>
    Control Solid(PanelContainer chip) { if (!_duel!.Full) return chip; var ground = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter }; ground.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Pn, Look.Pn, 0, 0)); return ground.With(chip); }

    async void Claim()
    {
        if (_asked) return;
        _asked = true;
        try { await Omnigrave.Play.Ask("duel.claim", new Body { ["roomId"] = _duel!.Room }); }
        catch (ApiError e) { App.Say(e.Message, true); }
        _asked = false;
    }
}
