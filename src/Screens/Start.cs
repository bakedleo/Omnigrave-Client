using Godot;

namespace Omnigrave.Screens;

/// <summary>While the server is asked who we are.</summary>
public partial class Waiting : Screen
{
    public override Behind Stage => Behind.Whole;
    public override bool Bar => false;
    public override void Build() => AddChild(new CenterContainer().Fill().With(new TextureRect { Texture = Look.Brand(Look.Light ? "lockup-light" : "lockup", 60) }));
}

public partial class NoServer(string why) : Screen
{
    public NoServer() : this("") { }
    public override Behind Stage => Behind.Whole;
    public override bool Bar => false;
    public override void Build() => AddChild(new CenterContainer().Fill().With(Ui.Panel("No Connection", Ui.Pad(Ui.Col(12, Ui.Lines(why), Ui.Button("Try Again", () => _ = App.It.Enter(), primary: true)), 16, 16)).Wide(340)));
}

public partial class SignIn : Screen
{
    public override Behind Stage => Behind.Whole;
    public override bool Bar => false;
    bool _second;

    public override void Build()
    {
        var login = Ui.Input();
        var password = Ui.Input(secret: true);
        var code = Ui.Input();
        var bad = Ui.Lines("", Look.Red2).Do(l => l.Visible = false);
        var codeField = Ui.Field("Code", code).Do(f => f.Visible = _second);
        password.RightIcon = null;
        Button go = null!;
        async void Send()
        {
            if (go.Disabled) return;
            bad.Visible = false;
            if (login.Text.Trim() == "") { login.GrabFocus(); return; }
            if (password.Text == "") { password.GrabFocus(); return; }
            go.Disabled = true;
            try { await Session.SignIn(login.Text.Trim(), password.Text, code.Text.Trim()); if (IsInstanceValid(this)) Route.Go("/"); return; }
            catch (ApiError e)
            {
                if (e.Code == "code_needed") { _second = codeField.Visible = true; code.GrabFocus(); }
                else { bad.Text = e.Message; bad.Visible = true; }
            }
            if (IsInstanceValid(go)) go.Disabled = false;
        }
        login.TextSubmitted += _ => password.GrabFocus();
        password.TextSubmitted += _ => Send();
        code.TextSubmitted += _ => Send();
        go = Ui.Button("Sign In", Send, primary: true, size: Step.Large).Grow();
        void Site(string at) => OS.ShellOpen(Api.Server + at);
        var body = Ui.Pad(Ui.Col(12,
            Ui.Pad(new TextureRect { Texture = Look.Brand(Look.Light ? "lockup-light" : "lockup", 58), StretchMode = TextureRect.StretchModeEnum.KeepCentered }, 0, 14, 0, 6),
            Ui.Field("Username or Email", login), Ui.Field("Password", password), codeField, bad, go,
            Ui.Row(Ui.Button("Create Account", () => Site("/")).Grow(), Ui.Button("Forgot Password", () => Site("/")).Grow())), 16, 12, 16, 16);
        var width = Math.Min(380, App.It.Size.X - 16);
        AddChild(new CenterContainer().Fill().With(Ui.Col(Ui.Panel("Sign In", body).Wide(width), Ui.Text(App.Version, Look.Dim).Do(l => l.HorizontalAlignment = HorizontalAlignment.Center))));
        if (!App.Touch) login.CallDeferred(Control.MethodName.GrabFocus);
    }
}
