namespace Omnigrave.Screens;

/// <summary>Reads large files of a game's pack. Unlike <see cref="Content"/> it lets go of the file afterwards: only what `read` returns stays in memory.</summary>
public static class CardData
{
    public static async Task<T> Read<T>(string game, string path, Func<J, T> read)
    {
        var at = $"games/{game}/{Session.Game(game)["version"].Str}/{path}";
        var file = Files.Cache(at);
        var bytes = File.Exists(file) ? await File.ReadAllBytesAsync(file) : null;
        if (bytes is null) { bytes = (await Api.Raw("GET", "/content/" + at)).Bytes; var got = bytes; _ = Task.Run(() => Files.Save(file, got)); }
        return await Task.Run(() => read(J.Parse(bytes)));
    }

    /// <summary>Call once a game's cards are all read: gives the memory the files took back to the device, a moment later and off the main thread.</summary>
    public static async void Tidy()
    {
        await Task.Delay(700).ConfigureAwait(false);
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
    }
}
