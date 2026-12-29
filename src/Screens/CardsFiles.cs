using System.Text;
using Godot;

namespace Omnigrave.Screens;

/// <summary>A file the player opened.</summary>
public sealed record CardFile(string Name, byte[] Bytes) { public string Text => Encoding.UTF8.GetString(Bytes).TrimStart('\uFEFF'); }

/// <summary>Opening and saving files with the system's own window.</summary>
public static class CardFiles
{
    /// <summary>False on a device without a window for files: offer the clipboard only.</summary>
    public static bool Can => OperatingSystem.IsIOS() || !OS.HasFeature("mobile") || DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile);

    static FileDialog Window(FileDialog.FileModeEnum mode, string[] endings)
    {
        var d = new FileDialog { FileMode = mode, Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = true, Size = new(760, 520) };
        if (endings.Length > 0) d.Filters = [string.Join(',', endings.Select(e => "*" + e))];
        d.Canceled += d.QueueFree;
        App.It.AddChild(d);
        return d;
    }

    /// <summary>`endings` such as ".ydk"; none for any file.</summary>
    public static async void Open(string[] endings, bool many, Action<List<CardFile>> then)
    {
        // An iPhone or iPad has a window of its own, for one file.
        if (OperatingSystem.IsIOS())
        {
            string? path;
            try { path = await IosFiles.Open(); } catch (ApiError e) { App.Say(e.Message, true); return; }
            if (path is null) return;
            if (FileAccess.GetFileAsBytes(path) is { Length: > 0 } bytes) then([new(System.IO.Path.GetFileName(path), bytes)]); else App.Say($"{System.IO.Path.GetFileName(path)} could not be read", true);
            return;
        }
        var d = Window(many ? FileDialog.FileModeEnum.OpenFiles : FileDialog.FileModeEnum.OpenFile, endings);
        void Read(string[] paths)
        {
            List<CardFile> got = [];
            foreach (var p in paths)
            {
                if (FileAccess.GetFileAsBytes(p) is { Length: > 0 } b) got.Add(new(System.IO.Path.GetFileName(p), b)); else App.Say($"{System.IO.Path.GetFileName(p)} could not be read", true);
            }
            d.QueueFree();
            if (got.Count > 0) then(got);
        }
        d.FileSelected += p => Read([p]);
        d.FilesSelected += Read;
        d.PopupCentered();
    }

    /// <summary>A name that every system takes for a file.</summary>
    public static string Clean(string name) => string.Concat(name.Where(c => c >= ' ' && !"\\/:*?\"<>|".Contains(c))).Trim(' ', '.') is { Length: > 0 } s ? s : "Deck";

    public static void Save(string name, string ending, byte[] bytes)
    {
        if (OperatingSystem.IsIOS()) { App.Try(() => AccountFiles.Save(Clean(name) + ending, bytes)); return; }
        var d = Window(FileDialog.FileModeEnum.SaveFile, [ending]);
        d.CurrentFile = Clean(name) + ending;
        d.FileSelected += p =>
        {
            if (!p.EndsWith(ending, StringComparison.OrdinalIgnoreCase)) p += ending;
            using var f = FileAccess.Open(p, FileAccess.ModeFlags.Write);
            if (f is null) App.Say("Not saved", true); else { f.StoreBuffer(bytes); App.Say("Saved"); }
            d.QueueFree();
        };
        d.PopupCentered();
    }
}
