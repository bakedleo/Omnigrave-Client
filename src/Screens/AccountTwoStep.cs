using Godot;

namespace Omnigrave.Screens;

/// <summary>Two-Step Sign-In: a code from an authenticator app besides the password.</summary>
partial class TwoStep : VBoxContainer
{
    J _start;
    List<string> _codes = [];

    public TwoStep() { SizeFlagsHorizontal = SizeFlags.ExpandFill; Draw_(); }

    void Draw_()
    {
        this.Clear();
        PageForm.Line password = new("password", "Current Password", Secret: true), code = new("code", "Code", Code: true);
        List<Control> parts = [];
        if (!Session.Me["hasPassword"].Bool) parts.Add(AccountSections.Pad(Ui.Text("Set a password first.")));
        else if (_codes.Count > 0)
        {
            var list = Ui.Lines(string.Join("\n", _codes), null, 15, 600);
            list.HorizontalAlignment = HorizontalAlignment.Center;
            parts.Add(AccountSections.Pad(Ui.Col(12, Ui.Caps("Recovery Codes"), list,
                Ui.Row(Ui.Button("Copy", () => { DisplayServer.ClipboardSet(string.Join("\n", _codes)); App.Say("Recovery Codes Copied"); }), Ui.Button("Saved", () => { _codes = []; Draw_(); }, primary: true)))));
        }
        else if (Session.Me["twoStep"].Bool)
            parts.Add(AccountSections.Pad(new PageForm("Turn Off", [password, code], async v =>
            {
                await Api.Post("/me/two-step/off", new Body { ["password"] = v["password"], ["code"] = v["code"] });
                await Session.Refresh();
                Later();
                return null;
            })));
        else if (!_start.None)
        {
            var secret = _start["secret"].Str;
            var spaced = string.Join(' ', secret.Chunk(4).Select(c => new string(c)));
            var picture = new TextureRect { Texture = ImageTexture.CreateFromImage(Qr.Picture(_start["address"].Str)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspect, TextureFilter = TextureFilterEnum.Nearest, CustomMinimumSize = new(200, 200), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
            var col = Ui.Col(12, picture, Ui.Lines(spaced, null, 14, 600).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center),
                Ui.Row(Ui.Button("Copy Key", () => { DisplayServer.ClipboardSet(secret); App.Say("Key Copied"); }),
                    // On a phone the authenticator is on the same screen: it opens by itself.
                    App.Touch ? Ui.Button("Open Authenticator", () => OS.ShellOpen(_start["address"].Str)) : null).Do(r => r.Alignment = BoxContainer.AlignmentMode.Center));
            parts.Add(AccountSections.Pad(col));
            parts.Add(AccountSections.Pad(new PageForm("Turn On", [code], async v =>
            {
                var got = await Api.Post("/me/two-step/on", new Body { ["code"] = v["code"] });
                _codes = got["recovery"].Strings;
                _start = default;
                await Session.Refresh();
                Later();
                return null;
            }, main: true)));
        }
        else
            parts.Add(AccountSections.Pad(new PageForm("Set Up", [password], async v =>
            {
                _start = await Api.Post("/me/two-step/start", new Body { ["password"] = v["password"] });
                Later();
                return null;
            })));
        AddChild(AccountSections.Plate("Two-Step Sign-In", [.. parts]));
    }
    void Later() { if (IsInstanceValid(this)) Callable.From(() => { if (IsInstanceValid(this)) Draw_(); }).CallDeferred(); }
}
