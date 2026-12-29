using Godot;

namespace Omnigrave.Screens;

/// <summary>The player's own page to fill in: picture, words, favorite game and who may see what.</summary>
partial class ProfileEdit : PageColumn
{
    static readonly (int, string)[] Who = [(0, "Only Me"), (1, "Friends"), (2, "Public")];
    readonly HFlowContainer _picture = Ui.Flow(8);

    public ProfileEdit() { }
    public ProfileEdit(J had, Action<bool> close)
    {
        Most = 600;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var form = new Body { ["bio"] = had["bio"].Str, ["game"] = had["game"].Str, ["details"] = had["details"].Int, ["view"] = had["view"].Int, ["copy"] = had["copy"].Int, ["stats"] = had["stats"].IntOr(1) };
        Picture();
        var col = Ui.Col(16, _picture, Ui.Field("About Me", PageParts.Area(had["bio"].Str, 3, 240, t => form["bio"] = t)),
            Ui.Field("Favorite Game", Ui.Select(Session.Games.Select(g => (g["id"].Str, g["name"].Str)).Prepend(("", "None")), had["game"].Str, g => form["game"] = g)), Ui.Caps("Privacy Across All Games"));
        OptionButton copies = null!;
        // Nobody can copy what they can't see.
        void Copies() { for (var i = 0; i < 3; i++) copies.SetItemDisabled(i, i > (int)form["view"]!); copies.Select((int)form["copy"]!); }
        foreach (var (key, name) in new[] { ("details", "View Profile Details"), ("stats", "View My Statistics"), ("view", "View My Decks"), ("copy", "Save Copies of My Decks") })
        {
            var pick = Ui.Select(Who, (int)form[key]!, v => { form[key] = v; form["copy"] = Math.Min((int)form["copy"]!, (int)form["view"]!); Copies(); }).Do(o => { o.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; o.CustomMinimumSize = new(130, o.CustomMinimumSize.Y); });
            if (key == "copy") copies = pick;
            col.AddChild(Ui.Row(12, Ui.Lines(name), pick));
        }
        Copies();
        Button save = null!;
        save = Ui.Button("Save Changes", () => { save.Disabled = true; App.Try(async () => { try { await Api.Post("/me/profile/save", form); close(true); } finally { if (IsInstanceValid(save)) save.Disabled = false; } }); }, primary: true);
        col.AddChild(Ui.Row(8, Ui.Space(), Ui.Button("Cancel", () => close(false)), save));
        AddChild(Ui.Panel("Edit Profile", Ui.Pad(col, 20, 16)));
    }

    void Picture()
    {
        _picture.Clear();
        var me = Session.Me;
        _picture.AddChild(new Face(me["name"].Str, me["picture"], 72));
        void Send(Func<Task<string?>> make)
        {
            foreach (var b in _picture.GetChildren().OfType<Button>()) b.Disabled = true;
            App.Try(async () =>
            {
                try
                {
                    var data = await make();
                    // Null means that the window was closed again.
                    if (data is null) return;
                    await Api.Post("/me/picture", new Body { ["data"] = data == "" ? null : data });
                    await Session.Refresh();
                }
                finally { if (IsInstanceValid(this)) Picture(); }
            });
        }
        _picture.AddChild(Ui.Button("Choose Picture", () => Send(async () =>
        {
            if (await AccountFiles.Picture() is not { } bytes) return null;
            return Convert.ToBase64String(await Task.Run(() => AccountFiles.Square(bytes)) ?? throw new ApiError("picture_bad", "Choose a PNG, JPEG or WebP picture.", 0));
        })));
        if (me["picture"].Str != "") _picture.AddChild(Ui.Button("Remove", () => Send(() => Task.FromResult<string?>(""))));
    }
}
