using Godot;

namespace Omnigrave.Screens;

/// <summary>Decks made by Claude, where the server has it switched on.</summary>
public static class AiDecks
{
    static readonly Dictionary<string, J> Status = [];
    static readonly HashSet<string> Asked = [];

    /// <summary>Whether to offer it. The first call asks the server and the answer counts from the next screen on.</summary>
    public static bool On(string game) { if (Asked.Add(game)) _ = Ask(game); return Status.TryGetValue(game, out var s) && s["on"].Bool; }
    public static async Task Ask(string game)
    {
        try { Status[game] = await Api.Get("/me/ai/" + Api.Part(game)); } catch (ApiError) { Asked.Remove(game); }
    }

    public static void Open(string game, string format, Action<J> made) { }
}
