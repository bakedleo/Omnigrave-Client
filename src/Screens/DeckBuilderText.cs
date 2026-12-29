using Godot;

namespace Omnigrave.Screens;

/// <summary>Decks as text: a list to copy or save, or one to paste, or files to open. For the builder and for a game's import over the list of decks.</summary>
public static class DeckText
{
    static readonly SystemFont Even = new() { FontNames = ["Consolas", "Menlo", "DejaVu Sans Mono", "Courier New", "monospace"] };
    /// <summary>A code on one line gets five lines, a list sixteen.</summary>
    static void Fit(TextEdit t, bool list) => t.CustomMinimumSize = new(0, Math.Min(list ? 320 : 112, App.Clear.Size.Y - 260));
    static TextEdit Box(string text, bool fixed_, string placeholder = "")
    {
        var t = new TextEdit { Text = text, Editable = !fixed_, PlaceholderText = placeholder, WrapMode = TextEdit.LineWrappingMode.Boundary, SelectingEnabled = true };
        Fit(t, !fixed_ || text.Contains('\n'));
        t.AddThemeFontOverride("font", Even);
        t.AddThemeFontSizeOverride("font_size", 13);
        t.AddThemeColorOverride("font_readonly_color", Look.Text);
        return t;
    }

    /// <summary>`read` and `files` return what named no card, or null when nothing was read. `files` null: text only. `ready` gets what closes the window.</summary>
    public static void Import(string placeholder, string[] endings, Func<string, Task<List<string>?>> read, Func<List<CardFile>, Task<List<string>?>>? files, string title = "Import Deck")
    {
        Action close = () => { };
        var body = Ui.Col(12);
        async void Run(Task<List<string>?> reading)
        {
            List<string>? missed;
            try { missed = await reading; } catch (ApiError e) { App.Say(e.Message, true); return; }
            if (missed is null || !GodotObject.IsInstanceValid(body)) return;
            if (missed.Count == 0) { close(); return; }
            var list = Ui.Col(2);
            foreach (var m in missed) list.AddChild(Ui.Lines(m, Look.Red2));
            body.Clear().With(Ui.Text($"Not Found: {missed.Count}", Look.Red2, 13, 700), Ui.Scroll(list).High(Math.Min(300, 20 * missed.Count + 8)), Ui.Row(Ui.Space(), Ui.Button("Done", () => close(), primary: true)));
        }
        var box = Box("", false, placeholder);
        var go = Ui.Button("Import", null, primary: true);
        go.Disabled = true;
        box.TextChanged += () => go.Disabled = box.Text.Trim() == "";
        go.Pressed += () => Run(read(box.Text));
        body.With(box, Ui.Row(files is null || !CardFiles.Can ? null : Ui.Button("Open File", () => CardFiles.Open(endings, true, f => Run(files(f)))),
            App.Touch ? Ui.Button("Paste", () => { box.Text = DisplayServer.ClipboardGet(); go.Disabled = box.Text.Trim() == ""; }) : null, Ui.Space(), go));
        close = App.Dialog(title, Ui.Pad(body, 16, 12, 16, 16), 540);
        if (!App.Touch) box.GrabFocus();
    }

    public static void Export(string name, List<DeckForm> forms)
    {
        if (forms.Count == 0) return;
        Action close = () => { };
        var at = forms[0];
        var box = Box(at.Text, true);
        var kept = forms.Find(f => f.Ending != "");
        var save = kept is null || !CardFiles.Can ? null : Ui.Button("Save " + kept.Ending);
        void Pick(DeckForm f) { at = f; box.Text = f.Text; Fit(box, f.Text.Contains('\n')); if (f.Ending != "") kept = f; if (save is not null) save.Text = "Save " + kept!.Ending; }
        if (save is not null) save.Pressed += () => CardFiles.Save(name, kept!.Ending, System.Text.Encoding.UTF8.GetBytes(kept.Text));
        close = App.Dialog("Export Deck", Ui.Pad(Ui.Col(12, forms.Count > 1 ? Ui.Choice(forms.Select(f => (f, f.Name)), at, Pick).Do(c => c.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin) : null, box,
            Ui.Row(Ui.Space(), save, Ui.Button("Copy", () => { DisplayServer.ClipboardSet(at.Text); App.Say("Copied"); close(); }, primary: true))), 16, 12, 16, 16), 540);
    }
}
