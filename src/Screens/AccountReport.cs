using Godot;

namespace Omnigrave.Screens;

/// <summary>Report a Problem: about the page, or on a duel about what stands on the table.</summary>
public static class Report
{
    /// <summary>What a duel screen lets a report take along. `Bot` when a bot sits at the table; `Context` gives the card in view and a picture of the board.</summary>
    public sealed record Duel(string Game, string? Room, Func<bool> Bot, Func<Task<(string? Card, Image? Board)>> Context);
    /// <summary>Set by a duel screen while it is open, null again when it closes.</summary>
    public static Duel? About;

    public static void Open()
    {
        var about = About;
        var path = Route.Path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var kind = "bug";
        string text = "", card = "";
        bool replay = about?.Room is not null, shot = true, decisions = false;
        Image? board = null;
        Action close = () => { };
        Button send = null!;

        // The picture is taken before the dialog covers the table.
        var body = Ui.Col(12);
        body.Named("Report");
        var checks = Ui.Col(8, Ui.Caps("Attached"));
        CheckBox? decided = null;
        CheckBox Check(string name, bool on, Action<bool> set)
        {
            var c = new CheckBox { Text = name, ButtonPressed = on, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
            Box(c);
            c.Toggled += v => set(v);
            return c;
        }
        if (about is not null)
            body.AddChild(Ui.Choice([("bug", "Bug"), ("bot", "Bot Behavior")], kind, k => { kind = k; if (k == "bot" && decided is not null) decided.ButtonPressed = true; }).Do(c => c.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin));
        var area = PageParts.Area("", PageParts.Low ? 3 : 5, 2000, t => { text = t; send.Disabled = t.Trim() == ""; });
        body.AddChild(Ui.Field("What Happened", area));
        var chip = Ui.Text("", Look.Muted, 12, 600, cut: true);
        if (about is not null)
        {
            var frame = new PanelContainer { CustomMinimumSize = new(170, 106), SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
            frame.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Pn2, Look.Line2, 1, 1));
            frame.AddChild(Ui.Icon("camera", 20, Look.Dim));
            if (about.Room is not null) checks.AddChild(Check("Replay to This Moment", true, v => replay = v));
            body.AddChild(Ui.Row(16, frame, checks));
            App.Try(async () =>
            {
                var (seen, picture) = await about.Context();
                if (!GodotObject.IsInstanceValid(body)) return;
                card = seen ?? "";
                chip.Text = card;
                if (picture is not null)
                {
                    board = picture;
                    frame.Clear();
                    frame.AddChild(new TextureRect { Texture = ImageTexture.CreateFromImage(picture), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, ClipContents = true });
                    checks.AddChild(Check("Board Screenshot", true, v => shot = v));
                }
                if (about.Bot()) checks.AddChild(decided = Check("Bot Decision Log", kind == "bot", v => decisions = v));
                decisions = decided is not null && kind == "bot";
            });
        }
        send = Ui.Button("Send", () =>
        {
            send.Disabled = true;
            App.Try(async () =>
            {
                try
                {
                    await Api.Post("/me/reports", new Body
                    {
                        ["kind"] = kind, ["game"] = about?.Game ?? (path.Length > 0 && !Session.Game(path[0]).None ? path[0] : "omnigrave"), ["text"] = text.Trim(),
                        ["logs"] = about is null ? $"Page: {(path.Length > 0 ? string.Join('/', path.Take(2)) : "home")}\n{Machine()}" : Machine(),
                        ["card"] = card == "" ? null : card, ["roomId"] = about?.Room, ["replay"] = replay && about?.Room is not null, ["decisions"] = decisions,
                        ["screenshot"] = shot && board is not null ? "data:image/png;base64," + Convert.ToBase64String(board.SavePngToBuffer()) : null
                    });
                    App.Say("Report Sent");
                    close();
                }
                finally { if (GodotObject.IsInstanceValid(send)) send.Disabled = text.Trim() == ""; }
            });
        }, primary: true);
        send.Disabled = true;
        body.AddChild(Ui.Row(8, chip, Ui.Button("Cancel", () => close()), send));
        close = App.Dialog("Report", Ui.Pad(body, 16, 14, 16, 16), 560);
        if (!App.Touch) area.CallDeferred(Control.MethodName.GrabFocus);
    }

    /// <summary>What a report says about the app and the machine.</summary>
    public static string Machine()
    {
        var size = DisplayServer.WindowGetSize();
        return $"Version: {App.Version}\nWindow: {size.X} x {size.Y} at {App.Scale:0.##}\nSystem: {OS.GetName()} {OS.GetVersion()}\nDevice: {OS.GetModelName()}\nGraphics: {RenderingServer.GetVideoAdapterName()}, quality {Settings.Quality}";
    }

    /// <summary>A tick box in the app's look.</summary>
    static void Box(CheckBox c)
    {
        ImageTexture Draw(bool on)
        {
            var image = new Image();
            var mark = on ? $"<path d=\"M4 8.5l3 3L13 5\" fill=\"none\" stroke=\"#{Look.OnGold.ToHtml(false)}\" stroke-width=\"2\"/>" : "";
            image.LoadSvgFromString($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"17\" height=\"17\"><rect x=\".5\" y=\".5\" width=\"16\" height=\"16\" fill=\"#{(on ? Look.Gold : Look.Bg0).ToHtml(false)}\" stroke=\"#{(on ? Look.GoldHi : Look.Line2).ToHtml(false)}\"/>{mark}</svg>", App.Scale);
            var t = ImageTexture.CreateFromImage(image);
            t.SetSizeOverride(new(17, 17));
            return t;
        }
        c.AddThemeIconOverride("checked", Draw(true)); c.AddThemeIconOverride("unchecked", Draw(false));
        foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed" }) c.AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        foreach (var k in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color", "font_focus_color" }) c.AddThemeColorOverride(k, Look.Text);
        foreach (var k in new[] { "checkbox_checked_color", "checkbox_unchecked_color" }) c.AddThemeColorOverride(k, Colors.White);
        c.AddThemeConstantOverride("h_separation", 8);
        c.CustomMinimumSize = new(0, App.Touch ? 36 : 24);
    }
}
