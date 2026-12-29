using System.Net.Http;
using System.Text.Json;
using Godot;
using Omnigrave.Screens;

namespace Omnigrave.Games.KeyForge;

/// <summary>The player's own decks on Decks of KeyForge, with their own key. The key stays on this device and goes to that website alone, which is asked only when the player presses a button.</summary>
static class MyDecks
{
    const string Site = "https://decksofkeyforge.com", KeyFile = "user://keyforge-dok.key";
    public const string Name = "Decks of KeyForge";
    readonly record struct Listed(string Source, string Name, string Line);
    // Refusals that would meet every deck after this one too.
    static readonly string[] Ends = ["offline", "signed_out", "import_no_key", "import_site", "no_import"];

    static string Lock => OS.GetUniqueId() + "keyforge";
    static string Key { get { if (!Godot.FileAccess.FileExists(KeyFile)) return ""; using var f = Godot.FileAccess.OpenEncryptedWithPass(KeyFile, Godot.FileAccess.ModeFlags.Read, Lock); return f?.GetAsText() ?? ""; } }
    static void Keep(string key)
    {
        if (key == "") { DirAccess.RemoveAbsolute(KeyFile); return; }
        using var f = Godot.FileAccess.OpenEncryptedWithPass(KeyFile, Godot.FileAccess.ModeFlags.Write, Lock);
        f?.StoreString(key);
    }

    static async Task<List<Listed>> Ask(string key)
    {
        using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(40) };
        using var ask = new HttpRequestMessage(HttpMethod.Get, Site + "/public-api/v1/my-decks");
        if (!ask.Headers.TryAddWithoutValidation("Api-Key", key)) throw new ApiError("site_signed_out", $"Your {Name} key: it holds signs a key can't have. Copy it again.", 0);
        try
        {
            using var got = await http.SendAsync(ask);
            if ((int)got.StatusCode is 401 or 403) throw new ApiError("site_signed_out", $"Your {Name} key: the website doesn't know it. Copy it again.", 401);
            if ((int)got.StatusCode == 429) throw new ApiError("import_busy", $"{Name} wants a pause. Try again in a minute.", 429);
            if (!got.IsSuccessStatusCode) throw new ApiError("import_site", $"{Name} did not answer. Try again later.", (int)got.StatusCode);
            return Read(J.Parse(await got.Content.ReadAsByteArrayAsync()));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { throw new ApiError("offline", $"{Name} can't be reached.", 0); }
        catch (JsonException) { throw new ApiError("import_bad", $"{Name} sent something this app can't read. Try again later.", 0); }
    }

    /// <summary>A wish isn't a deck the player has.</summary>
    static List<Listed> Read(J all) => [.. all.Where(r => !r["wishlist"].Bool || r["ownedByMe"].Bool).Select(r => r["deck"].IsObject ? r["deck"] : r).Where(d => Guid.TryParse(d["keyforgeId"].Str, out _))
        .Select(d => new Listed(d["keyforgeId"].Str, d["name"].Or("Deck " + d["keyforgeId"].Str[..8]), string.Join(" · ", new[] { d["expansion"].Str is { Length: > 0 } set ? Names.Set(set) : "" }.Concat(d["housesAndCards"].Select(h => Names.House(h["house"].Str))).Where(s => s != ""))))
        .DistinctBy(d => d.Source)];

    /// <summary>Decks that are here already, by name, cost no request. Saved names are cut to 60 letters.</summary>
    static HashSet<string> Here(List<Listed> of)
    {
        var names = DeckBook.Of(Catalog.Game).Select(d => d["name"].Str.ToLowerInvariant()).ToHashSet();
        return [.. of.Where(d => names.Contains(DeckBook.Cut(d.Name, 60).ToLowerInvariant())).Select(d => d.Source)];
    }

    /// <summary>`kept` runs when decks were added and the window is closed.</summary>
    public static void Open(Action kept)
    {
        var (key, busy, stop, listed, added) = (Key, false, false, false, 0);
        List<Listed> decks = [];
        HashSet<string> here = [], picked = [];
        var (said, bad, typed) = ("", "", "");
        var body = new MarginContainer();
        App.Dialog(Name, Ui.Pad(body, 16, 12, 16, 16), 700, () => { stop = true; if (added > 0) kept(); });

        bool There() => GodotObject.IsInstanceValid(body) && body.IsInsideTree();
        async void Work(Func<Task> job)
        {
            if (busy) return;
            (busy, stop, bad) = (true, false, "");
            Show();
            try { await job(); }
            catch (ApiError e) { bad = e.Message; if (e.Code == "site_signed_out") { Keep(""); key = ""; } }
            busy = false;
            if (There()) Show();
        }

        async Task List()
        {
            (decks, picked, said) = ([], [], "");
            await DeckBook.Load();
            decks = await Ask(key);
            here = Here(decks);
            listed = true;
        }

        async Task Bring(List<Listed> chosen)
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
            Tell("Done");
        }

        ScrollContainer? scroll = null;
        void Show()
        {
            var at = scroll is not null && GodotObject.IsInstanceValid(scroll) ? scroll.ScrollVertical : 0;
            scroll = null;
            body.Clear();
            var col = Ui.Col(8);
            body.AddChild(col);
            if (key == "")
            {
                Button save = null!;
                LineEdit input = null!;
                void Go() => Work(async () => { decks = await Ask(typed.Trim()); Keep(key = typed.Trim()); typed = ""; await DeckBook.Load(); here = Here(decks); listed = true; });
                input = Ui.Input("", typed, t => { typed = t; save.Disabled = t.Trim() == ""; }, true);
                input.TextSubmitted += _ => { if (!save.Disabled) Go(); };
                save = Ui.Button("Save", Go, primary: true).Do(b => b.Disabled = busy || typed.Trim() == "");
                input.Editable = !busy;
                col.With(Ui.Field($"Your {Name} Key", input), bad == "" ? null : Ui.Lines(bad, Look.Red2), Ui.Row(8, DeckPage.Credit("Get Your Key", Site + "/about/sellers-and-devs"), Ui.Space(), save));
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
            var foot = Ui.Flow(8, Ui.Button("Remove Key", () => { Keep(""); (key, decks, listed, said) = ("", [], false, ""); Show(); }, kind: "Ghost").Do(b => b.Disabled = busy), DeckPage.Credit("Deck data from Decks of KeyForge"));
            foot.Alignment = FlowContainer.AlignmentMode.End;
            if (busy) foot.AddChild(Ui.Button("Stop", () => stop = true));
            else if (!listed) foot.AddChild(Ui.Button("List Decks", () => Work(List), primary: true));
            else foot.With(Ui.Button("Import Selected", () => Work(() => Bring([.. decks.Where(d => picked.Contains(d.Source))]))).Do(b => b.Disabled = picked.Count == 0),
                Ui.Button("Import All", () => Work(() => Bring(decks)), primary: true).Do(b => b.Disabled = fresh.Count == 0));
            col.AddChild(foot);
        }

        if (key != "") Work(List); else Show();
    }
}
