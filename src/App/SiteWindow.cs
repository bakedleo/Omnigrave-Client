using Godot;

namespace Omnigrave;

/// <summary>Another website's own sign-in page, in a window of its own. The app never sees the password: the page sends a session header once the player
/// is signed in, and that is all that is taken. The window keeps nothing.</summary>
static class SiteWindow
{
    /// <param name="Page">Where to begin, on `Host`.</param>
    /// <param name="Prefix">What stands before the secret in the header.</param>
    public sealed record Ask(string Name, string Page, string Host, string Header, string Prefix);

    /// <summary>For trying where there is no such window: a file whose text is the answer.</summary>
    static string? Try => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--signed-in="))?[12..];

    /// <summary>This device can show one.</summary>
    public static bool Can =>
#if GODOT_WINDOWS
        true;
#else
        OperatingSystem.IsIOS() || Try is not null;
#endif

    static Task<string?>? _open;

    /// <summary>The secret, or null when the player closed the window. One window at a time: a second ask brings it to the front.</summary>
    public static async Task<string?> SignIn(Ask ask)
    {
        if (Try is { } file) return File.Exists(file) ? File.ReadAllText(file).Trim() : null;
        if (_open is { IsCompleted: false })
        {
#if GODOT_WINDOWS
            SiteWindowWindows.Front();
#endif
            return null;
        }
#if GODOT_WINDOWS
        var app = (IntPtr)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);
        _open = SiteWindowWindows.Open(ask, app, Path.Combine(OS.GetUserDataDir(), "signin"), Path.GetDirectoryName(OS.GetExecutablePath()) ?? "");
#else
        _open = SiteWindowIos.Open(ask);
#endif
        return await _open;
    }

    /// <summary>Watches what the site's own page sends, on that host alone. `tell` is how the page's world reaches the app, with `x` as the secret.</summary>
    public static string Script(Ask ask, string tell) => $$"""
        (() => {
          const wanted = {{J.Text(ask.Header.ToLowerInvariant())}}, prefix = {{J.Text(ask.Prefix)}};
          if (location.protocol !== "https:" || location.hostname !== {{J.Text(ask.Host)}}) return;
          let told = false;
          const look = (name, value) => {
            const text = String(value);
            if (told || String(name).toLowerCase() !== wanted || !text.startsWith(prefix) || text.length <= prefix.length) return;
            told = true;
            const x = text.slice(prefix.length);
            {{tell}};
          };
          const header = XMLHttpRequest.prototype.setRequestHeader;
          XMLHttpRequest.prototype.setRequestHeader = function (name, value) { look(name, value); return header.apply(this, arguments); };
          const send = window.fetch;
          window.fetch = function (to, how) {
            try { new Headers((how && how.headers) || (to && to.headers) || {}).forEach((value, name) => look(name, value)); } catch { }
            return send.apply(this, arguments);
          };
        })();
        """;
}
