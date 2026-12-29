using Godot;

namespace Omnigrave.Screens;

/// <summary>What the account brings to this device once somebody is signed in: the theme. Called once when the app starts.</summary>
public static class AccountStart
{
    static string _who = "";

    public static void Run()
    {
        AccountCrash.Watch();
        Session.Changed += () =>
        {
            var who = Session.Me["id"].Str;
            if (who == _who) return;
            _who = who;
            if (who == "") return;
            _ = Sync();
            Callable.From(AccountCrash.SignedIn).CallDeferred();
        };
    }

    static string Kept(string name) => Settings.More.GetValueOrDefault("theme." + name, "");
    static void Keep(string id, long at, bool sent)
    {
        Settings.Theme = id;
        Settings.More["theme.who"] = _who; Settings.More["theme.at"] = at.ToString(); Settings.More["theme.sent"] = sent ? "1" : "";
        Settings.Save();
    }
    static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>Another theme: shown at once, then kept with the account.</summary>
    public static void Choose(string theme)
    {
        if (theme == Settings.Theme) return;
        Keep(theme, Now, false);
        App.It.Rebuild();
        _ = Sync();
    }

    /// <summary>Takes the account's theme, after sending a choice that the server doesn't have yet. Without the server this device's stays.</summary>
    static async Task Sync()
    {
        var (who, at) = (_who, Kept("at"));
        _ = long.TryParse(at, out var since);
        try
        {
            var got = Kept("who") == who && at != "" && Kept("sent") == ""
                ? await Api.Put("/me/theme", new Body { ["theme"] = Settings.Theme, ["age"] = Math.Max(0, Now - since) })
                : await Api.Get("/me/theme");
            // Chosen anew or signed out meanwhile: that has its own way.
            if (who != _who || at != Kept("at")) return;
            var theme = got["theme"].Or("midnight");
            // A theme that only a newer app has stays the account's; here the last one goes on.
            if (!Look.ThemeNames.Contains(theme)) return;
            var other = theme != Settings.Theme;
            Keep(theme, since == 0 ? Now : since, true);
            if (other) App.It.Rebuild();
        }
        catch (ApiError) { }
    }
}
