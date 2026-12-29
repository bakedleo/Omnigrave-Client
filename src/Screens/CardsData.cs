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
}
