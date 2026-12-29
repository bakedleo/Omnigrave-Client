using Godot;

namespace Omnigrave.Screens;

/// <summary>A link that shows a deck to anyone, without an account.</summary>
static class DeckLink
{
    public static void Open(J deck)
    {
        var body = Ui.Col(12, Ui.Muted("Loading"));
        var close = App.Dialog($"Public Link · {DeckBook.Cut(deck["name"].Str, 28)}", Ui.Pad(body, 16, 12, 16, 16), 520);
        void Ask(string method) => App.Try(async () =>
        {
            var code = (await Api.Send(method, $"/decks/{deck["id"].Str}/link"))["code"].Str;
            if (!GodotObject.IsInstanceValid(body)) return;
            body.Clear();
            if (code == "") { body.AddChild(Ui.Row(Ui.Chip("Off"), Ui.Space(), Ui.Button("Create Link", () => Ask("POST"), "link", true))); return; }
            var address = Session.Info["address"].Or(Api.Server).TrimEnd('/') + "/#/shared/" + Uri.EscapeDataString(code);
            var show = Ui.Input("", address);
            show.Editable = false; show.SelectAllOnFocus = true;
            body.With(show, Ui.Row(Ui.Space(), Ui.Button("Turn Off", () => Ask("DELETE")), Ui.Button("Copy", () => { DisplayServer.ClipboardSet(address); App.Say("Deck link copied"); close(); }, "link", true)));
        });
        Ask("GET");
    }
}

/// <summary>Earlier versions of a deck, or the deleted decks of a game, each with its cards. Restore puts the shown one back.</summary>
static class DeckHistory
{
    static readonly Dictionary<string, J> Cards = [];

    /// <summary>`deck` null: the deleted decks.</summary>
    public static async void Open(string game, J? deck)
    {
        var close = () => { };
        var body = new MarginContainer().Do(b => b.AddChild(Ui.Pad(Ui.Muted("Loading", 14), 16, 20)));
        close = App.Dialog(deck is { } d ? $"History · {DeckBook.Cut(d["name"].Str, 28)}" : "Deleted Decks", body, 420);
        J list;
        try { list = await Api.Get(deck is { } one ? $"/decks/{one["id"].Str}/versions" : $"/decks/removed/{Api.Part(game)}"); }
        catch (ApiError e) { if (GodotObject.IsInstanceValid(body)) body.Clear().AddChild(Ui.Pad(Ui.Row(12, Ui.Lines(e.Message, Look.Red2), Ui.Button("Try Again", () => { close(); Open(game, deck); })), 16, 20)); return; }
        if (!GodotObject.IsInstanceValid(body)) return;
        if (list.Count == 0) { body.Clear().AddChild(Ui.Pad(Ui.Muted(deck is null ? "No Deleted Decks" : "No Earlier Versions", 14), 16, 20)); return; }
        close();

        var small = App.It.Size.X < 740;
        var shown = list[0];
        var view = Ui.Col(6);
        var rows = Ui.Col(0);
        var back = Ui.Button("Restore", null, "undo", true);
        void Rows()
        {
            rows.Clear();
            foreach (var v in list)
            {
                var on = v["id"].Str == shown["id"].Str;
                var n = Zones.From(v["zones"]).Cards;
                var tall = CardShape.Of(game).Tall;
                var words = Ui.Col(1, Ui.Text(deck is null ? v["name"].Str : When(v["changedAt"]), on ? Look.Gold2 : null, 13, 700, true), Ui.Text((deck is null ? When(v["removedAt"]) + " · " : "") + (n == 1 ? "1 card" : $"{n} cards"), Look.Muted, 12, 500, true)).Grow();
                words.Alignment = BoxContainer.AlignmentMode.Center;
                rows.AddChild(Ui.Item(Ui.Row(10, deck is null ? new DeckArt(game, v) { CustomMinimumSize = new(32, 32 * tall), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter } : null, words, deck is { } now ? Ui.Muted(Change(now, v), 12) : null), () => { shown = v; Rows(); Show(); }, on, deck is null ? 56 : 50));
            }
        }
        async void Show()
        {
            var v = shown;
            var zones = Zones.From(v["zones"]);
            var ids = zones.All.Distinct().Where(id => !Cards.ContainsKey(game + id)).ToList();
            try { for (var i = 0; i < ids.Count; i += 256) foreach (var c in await Api.Post($"/games/{Api.Part(game)}/preview", new Body { ["ids"] = ids.Skip(i).Take(256).ToList() })) Cards[game + c["id"].Str] = c; } catch (ApiError) { }
            if (!GodotObject.IsInstanceValid(view) || shown["id"].Str != v["id"].Str) return;
            view.Clear();
            view.AddChild(Ui.Lines(v["name"].Str, null, 15, 700));
            foreach (var part in Session.Game(game)["zones"])
            {
                if (!zones.TryGetValue(part["id"].Str, out var cards) || cards.Count == 0) continue;
                view.AddChild(Ui.Row(8, Ui.Caps(part["name"].Str, Look.Text), Ui.Text(cards.Count.ToString(), Look.Muted, 12, 700)));
                var flow = Ui.Flow(4);
                foreach (var id in cards)
                {
                    var c = Cards.GetValueOrDefault(game + id);
                    var key = c["image"].Str;
                    Control face = key == "" ? new PanelContainer { ClipContents = true }.Do(p => p.AddThemeStyleboxOverride("panel", LookTheme.Flat(Look.Pn2, Look.Line2, 3, 3))).With(Ui.Lines(c["name"].Or(id), null, 9, 600)) : CardUi.Picture(game, key);
                    face.CustomMinimumSize = new(58, 58 * CardShape.Of(game).Tall);
                    face.TooltipText = c["name"].Or(id); face.MouseFilter = Control.MouseFilterEnum.Pass;
                    flow.AddChild(face);
                }
                view.AddChild(flow);
            }
        }
        back.Pressed += () => App.Try(async () =>
        {
            back.Disabled = true;
            try
            {
                await Api.Post($"/decks/{shown["deck"].Or(deck?["id"].Str ?? "")}/versions/{shown["id"].Str}/restore");
                try { await DeckBook.Load(); } catch (ApiError) { }
                App.Say($"\"{shown["name"].Str}\" restored");
                close();
            }
            finally { if (GodotObject.IsInstanceValid(back)) back.Disabled = false; }
        });
        var high = Math.Min(660, App.Clear.Size.Y - 90);
        Control left = Ui.Scroll(rows), right = Ui.Scroll(Ui.Pad(view, 4, 0, 12, 0));
        Control both = small ? Ui.Col(8, left.High(Math.Min(180, high * .35f)).Do(l => l.SizeFlagsVertical = Control.SizeFlags.Fill), right) : Ui.Row(12, left.Wide(280).Do(l => l.SizeFlagsHorizontal = Control.SizeFlags.Fill), right);
        both.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        close = App.Dialog(deck is { } x ? $"History · {DeckBook.Cut(x["name"].Str, small ? 18 : 40)}" : "Deleted Decks", Ui.Pad(Ui.Col(10, both, Ui.Row(Ui.Space(), back)), 12, 10, 12, 12).High(high), 1100);
        Rows(); Show();
    }

    static string When(J time) => time.Time is { } t ? t.ToLocalTime().ToString("MMM d, yyyy, h:mm tt", System.Globalization.CultureInfo.InvariantCulture) : "";

    /// <summary>What came in and went out from a version to the deck as it is.</summary>
    static string Change(J deck, J then)
    {
        Zones now = Zones.From(deck["zones"]), old = Zones.From(then["zones"]);
        static int Less(Zones a, Zones b) { var left = b.All.ToList(); return a.All.Count(id => !left.Remove(id)); }
        int came = Less(now, old), went = Less(old, now);
        if (came + went > 0) return string.Join(' ', new[] { came > 0 ? $"+{came}" : "", went > 0 ? $"-{went}" : "" }.Where(s => s != ""));
        return DeckBook.SideMoves(old, now).Count is > 0 and var m ? $"{m} moved" : then["name"].Str != deck["name"].Str ? "Renamed" : "";
    }
}

/// <summary>A deck's own card back: a picture of the player's, cut to the card, or another one of the game's.</summary>
static class DeckBack
{
    const int Most = 400_000, Wide = 600;

    public static void Open(string game, J deck)
    {
        var id = deck["id"].Str;
        var g = Games.For(game);
        var tall = CardShape.Of(game).Tall;
        string File_(string path) => $"/content/games/{game}/{Session.Game(game)["version"].Str}/{path}";
        Vector2 Room() { var full = new Vector2(220, MathF.Round(220 * tall)); return App.Clear.Size.Y < 560 ? full * Math.Clamp((App.Clear.Size.Y - 200) / full.Y, .4f, 1) : full; }
        var size = Room();
        Image? picture = null;
        var spot = new Vector2(.5f, .5f);
        var art = new CardArt(DeckBook.BackOf(id) ?? File_(g.CardBack!)) { StretchMode = TextureRect.StretchModeEnum.Scale, Material = CardShape.Of(game).Cut, CustomMinimumSize = size };
        var held = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
        var frame = new Control { CustomMinimumSize = size, ClipContents = true, Visible = false, MouseDefaultCursorShape = Control.CursorShape.Drag }.With(held);
        var save = Ui.Button("Save", null, primary: true);
        save.Disabled = true;
        Action close = () => { };
        var standard = DeckBook.BackOf(id) is null ? null : Ui.Button("Standard Back", null, "undo");

        float Fit() => Math.Max(size.X / picture!.GetWidth(), size.Y / picture.GetHeight());
        void Lay() { if (picture is null) return; held.Size = new Vector2(picture.GetWidth(), picture.GetHeight()) * Fit(); held.Position = (size - held.Size) * spot; }
        void Take(byte[] bytes)
        {
            var got = bytes.Length > 30_000_000 ? null : AccountFiles.Upright(bytes);
            if (got is null) { App.Say("This picture can't be opened", true); return; }
            (picture, spot) = (got, new(.5f, .5f));
            held.Texture = ImageTexture.CreateFromImage(got);
            art.Visible = false; frame.Visible = true; save.Disabled = false;
            standard?.Hide();
            Lay();
        }
        // A turned phone has another height.
        void Turn() { size = Room(); art.CustomMinimumSize = frame.CustomMinimumSize = size; Lay(); }
        frame.TreeEntered += () => App.It.Resized += Turn;
        frame.TreeExiting += () => App.It.Resized -= Turn;
        // Dragging moves the part of the picture that shows.
        frame.GuiInput += e =>
        {
            if (picture is null || e is not InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } m) return;
            var spare = held.Size - size;
            spot = new(spare.X < 1 ? spot.X : Math.Clamp(spot.X - m.Relative.X / spare.X, 0, 1), spare.Y < 1 ? spot.Y : Math.Clamp(spot.Y - m.Relative.Y / spare.Y, 0, 1));
            Lay();
        };
        byte[]? Cut()
        {
            var part = size / Fit();
            var at = (new Vector2(picture!.GetWidth(), picture.GetHeight()) - part) * spot;
            var cut = picture.GetRegion(new((Vector2I)at.Round(), (Vector2I)part.Round().Max(Vector2.One)));
            cut.ClearMipmaps();
            if (cut.IsCompressed()) cut.Decompress();
            cut.Convert(Image.Format.Rgba8);
            cut.Resize(Wide, (int)MathF.Round(Wide * tall), Image.Interpolation.Lanczos);
            // Clear parts get a dark card behind them.
            var card = Image.CreateEmpty(cut.GetWidth(), cut.GetHeight(), false, Image.Format.Rgba8);
            card.Fill(new Color("101318"));
            card.BlendRect(cut, new(0, 0, cut.GetWidth(), cut.GetHeight()), Vector2I.Zero);
            card.Convert(Image.Format.Rgb8);
            foreach (var q in new[] { .92f, .82f, .7f, .5f, .3f }) if (card.SaveJpgToBuffer(q) is { Length: > 0 and <= Most } bytes) return bytes;
            return null;
        }
        void Send(byte[]? jpeg, string said) => App.Try(async () => { save.Disabled = true; try { await DeckBook.SetBack(id, jpeg); App.Say(said); close(); } finally { if (GodotObject.IsInstanceValid(save)) save.Disabled = picture is null; } });
        save.Pressed += () => { if (Cut() is { } b) Send(b, "Card back saved"); else App.Say("This picture can't be saved", true); };
        var picks = Ui.Flow(6);
        foreach (var (name, path) in g.MoreBacks) picks.AddChild(Ui.Button(name, () => App.Try(async () => { var b = (await Api.Raw("GET", File_(path))).Bytes; if (GodotObject.IsInstanceValid(save)) Take(b); })));
        if (CardFiles.Can) picks.AddChild(Ui.Button("Choose Picture", () => App.Try(async () => { if (await AccountFiles.Picture() is { } b && GodotObject.IsInstanceValid(save)) Take(b); }), "up"));
        if (standard is not null) { standard.Pressed += () => Send(null, "Card back removed"); picks.AddChild(standard); }
        close = App.Dialog($"Card Back · {DeckBook.Cut(deck["name"].Str, 20)}", Ui.Pad(Ui.Col(14, new CenterContainer().With(art, frame), picks, Ui.Row(Ui.Space(), save)), 16, 14, 16, 16), 420);
    }
}
