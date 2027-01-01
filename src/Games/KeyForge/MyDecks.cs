using System.Net.Http;
using System.Text.Json;
using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Games.KeyForge;

/// <summary>A website that knows which decks a player has. Their key or sign-in stays on this device and goes to that website alone, which is asked only when the player presses a button.</summary>
abstract class DeckSite(string id, string name, string host)
{
    public readonly record struct Listed(string Source, string Name, string Line);

    public string Name => name;
    /// <summary>The website's own page to sign in on. Without one the player pastes a key.</summary>
    public virtual SiteWindow.Ask? SignIn => null;
    /// <summary>Where a player finds their key.</summary>
    public virtual string KeyPage => "";
    protected abstract (string Header, string Value) Say(string secret);
    /// <summary>One page of the list, from 1, and whether there are more.</summary>
    public abstract Task<(List<Listed> Decks, bool More)> Page(string secret, int page);

    /// <summary>The ones this device can ask.</summary>
    public static IEnumerable<DeckSite> All => new DeckSite[] { new DokSite(), new VaultSite() }.Where(s => s.SignIn is null || SiteWindow.Can);

    // ---- what is kept ----
    static string Lock => OS.GetUniqueId() + "keyforge";
    string FileName => $"user://keyforge-{id}-{string.Concat(Session.Me["id"].Str.Where(char.IsAsciiLetterOrDigit))}.key";
    /// <summary>The key or sign-in of whoever is signed in to Omnigrave. Empty when there is none.</summary>
    public string Secret
    {
        get
        {
            // Up to 0.2-20 there was one for everybody on the device.
            var old = $"user://keyforge-{id}.key";
            if (Godot.FileAccess.FileExists(old)) { if (Godot.FileAccess.FileExists(FileName)) DirAccess.RemoveAbsolute(old); else DirAccess.RenameAbsolute(old, FileName); }
            if (!Godot.FileAccess.FileExists(FileName)) return "";
            using var f = Godot.FileAccess.OpenEncryptedWithPass(FileName, Godot.FileAccess.ModeFlags.Read, Lock);
            return f?.GetAsText() ?? "";
        }
        set
        {
            if (value == "") { DirAccess.RemoveAbsolute(FileName); return; }
            using var f = Godot.FileAccess.OpenEncryptedWithPass(FileName, Godot.FileAccess.ModeFlags.Write, Lock);
            f?.StoreString(value);
        }
    }

    // ---- asking ----
    /// <summary>For trying: OMNIGRAVE_SITES=http://127.0.0.1:5090 stands in for the websites. Each is then a folder there, named after its host.</summary>
    static readonly string Stand = OS.GetEnvironment("OMNIGRAVE_SITES").TrimEnd('/');
    static readonly System.Net.Http.HttpClient Http = new(new SocketsHttpHandler { AutomaticDecompression = System.Net.DecompressionMethods.All, UseCookies = false, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(40) };

    protected async Task<J> Get(string secret, string path)
    {
        using var ask = new HttpRequestMessage(HttpMethod.Get, (Stand == "" ? "https://" + host : $"{Stand}/{host}") + path);
        ask.Headers.UserAgent.ParseAdd("Omnigrave-deck-import/1.0");
        ask.Headers.Accept.ParseAdd("application/json");
        var (header, value) = Say(secret);
        if (!ask.Headers.TryAddWithoutValidation(header, value)) throw new ApiError("site_signed_out", $"Your {Name} key: it holds signs a key can't have. Copy it again.", 0);
        try
        {
            using var got = await Http.SendAsync(ask);
            if ((int)got.StatusCode is 401 or 403) throw new ApiError("site_signed_out", SignIn is null ? $"Your {Name} key: the website doesn't know it. Copy it again." : $"{Name}: your sign-in has ended. Sign in again.", 401);
            if ((int)got.StatusCode == 429) throw new ApiError("import_busy", $"{Name} wants a pause. Try again in a minute.", 429);
            if (!got.IsSuccessStatusCode) throw new ApiError("import_site", $"{Name} did not answer. Try again later.", (int)got.StatusCode);
            return J.Parse(await got.Content.ReadAsByteArrayAsync());
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { throw new ApiError("offline", $"{Name} can't be reached.", 0); }
        catch (JsonException) { throw Unread; }
    }
    protected ApiError Unread => new("import_bad", $"{Name} sent something this app can't read. Try again later.", 0);

    protected static Listed One(J d, string source, IEnumerable<string> line) => new(source, d["name"].Or("Deck " + source[..8]), string.Join(" · ", line.Where(s => s != "")));
}

/// <summary>Decks of KeyForge, with the player's own key. It sends everything at once.</summary>
sealed class DokSite() : DeckSite("dok", "Decks of KeyForge", "decksofkeyforge.com")
{
    public override string KeyPage => "https://decksofkeyforge.com/about/sellers-and-devs";
    protected override (string, string) Say(string secret) => ("Api-Key", secret);

    public override async Task<(List<Listed>, bool)> Page(string secret, int page)
    {
        var all = await Get(secret, "/public-api/v1/my-decks");
        if (!all.IsList) throw Unread;
        // A wish isn't a deck the player has.
        return ([.. all.Where(r => !r["wishlist"].Bool || r["ownedByMe"].Bool).Select(r => r["deck"].IsObject ? r["deck"] : r).Where(d => Guid.TryParse(d["keyforgeId"].Str, out _))
            .Select(d => One(d, d["keyforgeId"].Str, new[] { d["expansion"].Str is { Length: > 0 } set ? Names.Set(set) : "" }.Concat(d["housesAndCards"].Select(h => Names.House(h["house"].Str)))))], false);
    }
}

/// <summary>The Master Vault, signed in on its own page.</summary>
sealed class VaultSite() : DeckSite("vault", "Master Vault", Host)
{
    const string Host = "www.keyforgegame.com";
    const int Size = 10;
    string _player = "";

    public override SiteWindow.Ask SignIn => new(Name, $"https://{Host}/my-decks", Host, "Authorization", "Token ");
    protected override (string, string) Say(string secret) => ("Authorization", "Token " + secret);

    public override async Task<(List<Listed>, bool)> Page(string secret, int page)
    {
        // The list lies under the player's own ID, which their profile gives.
        if (page == 1 || _player == "") _player = Guid.TryParse((await Get(secret, "/api/users/self/"))["data"]["id"].Str, out var id) ? id.ToString() : throw Unread;
        var got = await Get(secret, $"/api/users/v2/{_player}/decks/?page={page}&page_size={Size}&search=&ordering=-date");
        var rows = got["data"];
        if (!rows.IsList) throw Unread;
        List<Listed> decks = [.. rows.Where(d => Guid.TryParse(d["id"].Str, out _)).Select(d => One(d, d["id"].Str, d["_links"]["houses"].Select(h => Names.House(h.Str))))];
        if (rows.Count > 0 && decks.Count == 0) throw Unread;
        return (decks, rows.Count > 0 && page * Size < got["count"].Int);
    }
}

/// <summary>The window in which a player lists their decks on a website and brings them in.</summary>
static class MyDecks
{
    // Refusals that would meet every deck after this one too.
    static readonly string[] Ends = ["offline", "signed_out", "sign_in", "import_no_key", "import_site", "no_import"];

    /// <summary>Decks that are here already, by name, cost no request. Saved names are cut to 60 letters.</summary>
    static HashSet<string> Here(List<DeckSite.Listed> of)
    {
        var names = DeckBook.Of(Catalog.Game).Select(d => d["name"].Str.ToLowerInvariant()).ToHashSet();
        return [.. of.Where(d => names.Contains(DeckBook.Cut(d.Name, 60).ToLowerInvariant())).Select(d => d.Source)];
    }

    /// <summary>`kept` runs when decks were added and the window is closed.</summary>
    public static void Open(DeckSite site, Action kept)
    {
        var (secret, busy, stop, listed, added) = (site.Secret, false, false, false, 0);
        List<DeckSite.Listed> decks = [];
        HashSet<string> here = [], picked = [];
        var (said, bad, typed) = ("", "", "");
        var body = new MarginContainer();
        App.Dialog(site.Name, Ui.Pad(body, 16, 12, 16, 16), 700, () => { stop = true; if (added > 0) kept(); });

        bool There() => GodotObject.IsInstanceValid(body) && body.IsInsideTree();
        async void Work(Func<Task> job)
        {
            if (busy) return;
            (busy, stop, bad) = (true, false, "");
            Show();
            try { await job(); }
            catch (ApiError e) { bad = e.Message; if (e.Code == "site_signed_out") { site.Secret = secret = ""; (decks, listed, said) = ([], false, ""); } }
            busy = false;
            if (There()) Show();
        }

        // Page after page until the website has no more, or Stop.
        async Task List(string with)
        {
            (decks, picked, here, said, listed) = ([], [], [], "", false);
            await DeckBook.Load();
            for (var page = 1; !stop; page++)
            {
                if (page > 1) { await Task.Delay(500); if (stop) break; }
                var (got, more) = await site.Page(with, page);
                if (secret != with) site.Secret = secret = with;
                var fresh = got.Where(d => decks.All(h => h.Source != d.Source)).DistinctBy(d => d.Source).ToList();
                decks.AddRange(fresh);
                here = Here(decks);
                if (There()) Show();
                if (!more || fresh.Count == 0) break;
            }
            listed = true;
        }

        async Task Bring(List<DeckSite.Listed> chosen)
        {
            int done = 0, had = 0, failed = 0;
            var more = 0;
            void Tell(string word) { said = $"{word}: {done} of {chosen.Count}. Added {more}, already here {had}{(failed > 0 ? $", failed {failed}" : "")}"; if (There()) Show(); }
            for (var i = 0; i < chosen.Count && !stop;)
            {
                var d = chosen[i];
                if (here.Contains(d.Source)) had++;
                else
                {
                    try
                    {
                        var got = await Api.Post($"/me/import/{Catalog.Game}", new Body { ["input"] = d.Source });
                        if (stop) break;
                        if (await Decklist.Keep(got["deck"]) is null) { more++; added++; } else had++;
                        here.Add(d.Source);
                    }
                    catch (ApiError e) when (e.Code == "import_busy")
                    {
                        // Over the server's limit for a minute: wait and go on.
                        Tell("Waiting");
                        for (var s = 0; s < 60 && !stop; s++) await Task.Delay(1000);
                        continue;
                    }
                    catch (ApiError e) { failed++; bad = $"{d.Name}: {e.Message}"; if (Ends.Contains(e.Code)) { done++; break; } }
                }
                i++; done++;
                Tell("Importing");
            }
            picked = [];
            Tell(stop ? "Stopped" : "Done");
        }

        ScrollContainer? scroll = null;
        void Show()
        {
            var at = scroll is not null && GodotObject.IsInstanceValid(scroll) ? scroll.ScrollVertical : 0;
            scroll = null;
            body.Clear();
            var col = Ui.Col(8);
            body.AddChild(col);
            if (secret == "" && site.SignIn is { } page)
            {
                // The website is asked with what its page gave, and only when that works is it kept.
                async Task Enter() { if (await SiteWindow.SignIn(page) is { } got && There()) await List(got); }
                if (bad != "") col.AddChild(Ui.Lines(bad, Look.Red2));
                col.AddChild(Ui.Row(8, DeckPage.Credit(page.Host, page.Page), Ui.Space(), Ui.Button("Sign In", () => Work(Enter), primary: true).Do(b => b.Disabled = busy)));
                return;
            }
            if (secret == "")
            {
                Button save = null!;
                LineEdit input = null!;
                void Go() => Work(async () => { await List(typed.Trim()); typed = ""; });
                input = Ui.Input("", typed, t => { typed = t; save.Disabled = t.Trim() == ""; }, true);
                input.TextSubmitted += _ => { if (!save.Disabled) Go(); };
                save = Ui.Button("Save", Go, primary: true).Do(b => b.Disabled = busy || typed.Trim() == "");
                input.Editable = !busy;
                col.With(Ui.Field($"Your {site.Name} Key", input), bad == "" ? null : Ui.Lines(bad, Look.Red2), Ui.Row(8, DeckPage.Credit("Get Your Key", site.KeyPage), Ui.Space(), save));
                if (!busy && !App.Touch) Callable.From(() => { if (GodotObject.IsInstanceValid(input)) input.GrabFocus(); }).CallDeferred();
                return;
            }
            if (decks.Count > 0)
            {
                var rows = Ui.Col(0);
                foreach (var d in decks)
                {
                    if (rows.GetChildCount() > 0) rows.AddChild(Ui.Line());
                    var (have, on) = (here.Contains(d.Source), picked.Contains(d.Source));
                    var box = Ui.Icon(have || on ? "check" : "plus", 14, have ? Look.Dim : on ? Look.Gold : Look.Line2);
                    var (name, line) = (Ui.Text(d.Name, have ? Look.Muted : null, 13, 700, true), Ui.Text(have ? "Imported" : d.Line, Look.Muted, 12, 500, true));
                    Control inside = App.Upright ? Ui.Row(8, box, Ui.Col(0, name, line).Do(c => c.Alignment = BoxContainer.AlignmentMode.Center).Grow()) : Ui.Row(8, box, name, line.Do(l => l.HorizontalAlignment = HorizontalAlignment.Right));
                    rows.AddChild(Ui.Item(inside, have || busy ? null : () => { if (!picked.Remove(d.Source)) picked.Add(d.Source); Show(); }, on, App.Upright ? 48 : 36));
                }
                var frame = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Pass };
                frame.AddThemeStyleboxOverride("panel", LookTheme.Flat(Colors.Transparent, Look.Line, 1, 1));
                scroll = Ui.Scroll(rows).High(Math.Min(App.It.Size.Y * .45f, Math.Min(360, decks.Count * (App.Upright ? 49 : 37))));
                col.AddChild(frame.With(scroll));
                Callable.From(() => { if (scroll is not null && GodotObject.IsInstanceValid(scroll)) scroll.ScrollVertical = at; }).CallDeferred();
            }
            else if (listed && !busy) col.AddChild(Ui.Muted("No decks"));
            if (said != "") col.AddChild(Ui.Text(said, null, 13, 600));
            if (bad != "") col.AddChild(Ui.Lines(bad, Look.Red2));
            var fresh = decks.Where(d => !here.Contains(d.Source)).ToList();
            Control[] about = [Ui.Button(site.SignIn is null ? "Remove Key" : "Sign Out", () => { site.Secret = secret = ""; (decks, listed, said, bad) = ([], false, "", ""); Show(); }, kind: "Ghost").Do(b => b.Disabled = busy), DeckPage.Credit("Deck data from Decks of KeyForge")];
            // Upright there is no room for all of it side by side.
            Container foot = App.Upright ? Ui.Flow(8, about).Do(f => f.Alignment = FlowContainer.AlignmentMode.End) : Ui.Row(8, [.. about, Ui.Space()]);
            if (busy) foot.AddChild(Ui.Button("Stop", () => stop = true));
            else if (!listed) foot.AddChild(Ui.Button("List Decks", () => Work(() => List(secret)), primary: true));
            else foot.With(Ui.Button("Import Selected", () => Work(() => Bring([.. decks.Where(d => picked.Contains(d.Source))]))).Do(b => b.Disabled = picked.Count == 0),
                Ui.Button("Import All", () => Work(() => Bring(decks)), primary: true).Do(b => b.Disabled = fresh.Count == 0));
            col.AddChild(foot);
        }

        if (secret != "") Work(() => List(secret)); else Show();
    }
}
