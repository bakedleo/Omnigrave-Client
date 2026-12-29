using Omnigrave.Screens;

namespace Omnigrave.Games.Ygo;

/// <summary>The decks of YGO Omega on this computer. Its files are only read, never written.</summary>
sealed class OmegaSource : IDeckSource
{
    const string Folder = "YGO Omega";
    public string Name => Folder;
    const long Most = 64 << 20;

    /// <summary>A folder said in the settings file comes before the usual ones.</summary>
    static IEnumerable<string> Places()
    {
        if (Settings.More.TryGetValue("ygo.omega", out var said) && said != "") yield return said;
        if (!OperatingSystem.IsWindows()) yield break;
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Folder);
        foreach (var disk in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
            foreach (var under in new[] { "", "Games", "Program Files", "Program Files (x86)" }) yield return Path.Combine(disk.RootDirectory.FullName, under, Folder);
    }

    string _files = "";
    string? Files()
    {
        if (_files != "" && Directory.Exists(_files)) return _files;
        return _files = Places().Select(p => Path.Combine(p, "YGO Omega_Data", "Files")).FirstOrDefault(Directory.Exists) ?? "";
    }

    /// <summary>The library, or its last backup, and the decks that lie beside it as files.</summary>
    static IEnumerable<FileInfo> Lists(string at) => new[] { Path.Combine(at, "Player.data"), Path.Combine(at, "Backup", "Decks_latest.csv") }.Select(p => new FileInfo(p)).Where(f => f.Exists && f.Length <= Most);
    static IEnumerable<FileInfo> Loose(string at) => new[] { "Imports", "Decks" }.Select(p => new DirectoryInfo(Path.Combine(at, p))).Where(d => d.Exists).SelectMany(d => d.EnumerateFiles("*.ydk")).Where(f => f.Length <= 1 << 20).OrderBy(f => f.FullName, StringComparer.Ordinal);

    public string? Stamp()
    {
        if (Files() is not { Length: > 0 } at) return null;
        try { return string.Join('|', Lists(at).Concat(Loose(at)).Select(f => $"{f.Name} {f.Length} {f.LastWriteTimeUtc.Ticks}")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return ""; }
    }

    static byte[] Bytes(FileInfo f)
    {
        // YGO Omega may have it open.
        using var from = new FileStream(f.FullName, FileMode.Open, System.IO.FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var to = new MemoryStream();
        from.CopyTo(to);
        return to.ToArray();
    }

    public async Task<List<Deck>?> Read()
    {
        if (Files() is not { Length: > 0 } at) return null;
        var files = await Task.Run(() =>
        {
            List<CardFile> got = [];
            foreach (var f in Lists(at))
            {
                var one = new CardFile(f.Name, Bytes(f));
                if ((f.Name == "Player.data" ? Omega.Library(one.Bytes) : Omega.Backup(one.Text)) is null) continue;
                got.Add(one);
                break;
            }
            if (got.Count == 0 && Lists(at).Any()) return null;
            got.AddRange(Loose(at).Select(f => new CardFile(f.Name, Bytes(f))));
            return got;
        });
        if (files is null) return null;
        var all = await Catalog.Load();
        return [.. Codes.Read(all, files).Where(d => d.Zones.Cards > 0).Select(d => DeckPick.Made(all, d, d.Unknown.Count > 0 ? $"{Name} · {d.Unknown.Count} not found" : Name))];
    }
}
