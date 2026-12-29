using Godot;

namespace Omnigrave.Screens;

/// <summary>All finished duels of the player, newest first.</summary>
static class ProfileDuels
{
    public static Control Make(bool inside) => new Finder("/me/results/find", "results", "Opponent or Deck", "No duels yet", Line, kinds: true, inside: inside);

    static Control Line(J r)
    {
        var wide = PageParts.Room.X > 640;
        Label Side(string text, float room) => Ui.Text(text, Look.Muted).Do(l => { l.CustomMinimumSize = new(Look.Px((int)room), 0); l.HorizontalAlignment = HorizontalAlignment.Right; });
        var play = Ui.IconButton("play", "Replay", () => Route.Go($"/{r["game"].Str}/replay/{Api.Part(r["replay"].Str)}"), Step.Small);
        if (r["replay"].None) { play.Disabled = true; play.Modulate = Colors.Transparent; play.MouseFilter = Control.MouseFilterEnum.Ignore; play.FocusMode = Control.FocusModeEnum.None; }
        return Ui.Col(0, Ui.Pad(Ui.Row(12, DuelText.Result(r, 20),
            Ui.Col(1, Ui.Text(DuelText.Opponent(r), null, 13, 700, cut: true), Ui.Text(r["deck"].Str, Look.Muted, 13, cut: true)).Grow(share: 1.2f).Do(c => c.Alignment = BoxContainer.AlignmentMode.Center),
            wide ? Ui.Text(DuelText.Game(r["game"].Str), Look.Muted, cut: true) : null, wide ? Side(DuelText.Minutes(r["seconds"].Int), 60) : null, Side(DuelText.ShortDay(r["at"]), 84), play).High(52), 12, 0), Ui.Line());
    }
}
