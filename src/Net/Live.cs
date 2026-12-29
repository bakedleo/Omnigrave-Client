using System.Collections.Concurrent;
using System.Net.Http.Headers;
using Godot;

namespace Omnigrave;

/// <summary>
/// The server's news, over one open line that is opened again when it drops: a game got new cards or pictures. Open screens hear
/// <see cref="Updated"/>, on the main thread, once <see cref="Session"/> knows the new version.
/// </summary>
public partial class Live : Node
{
    /// <summary>What is new of a game: its data (cards, rules, layouts), its pictures, or both.</summary>
    public static event Action<string, bool, bool>? Updated;

    static Live? _it;
    /// <summary>Begins to listen, once for the whole run of the app.</summary>
    public static void Start() { if (_it is not null) return; _it = new() { Name = "Live" }; App.It.AddChild(_it); _ = Task.Run(Listen); }

    static readonly ConcurrentQueue<string> News = new();
    static readonly System.Net.Http.HttpClient Line = new(new SocketsHttpHandler { UseCookies = false }) { Timeout = Timeout.InfiniteTimeSpan };
    static string _content = "";
    static bool _asking;

    static volatile CancellationTokenSource _nap = new();
    /// <summary>After a sleep: the old line is dead.</summary>
    public static void Wake() { var old = _nap; _nap = new(); old.Cancel(); }

    static async Task Listen()
    {
        var wait = 5000;
        while (true)
        {
            var nap = _nap.Token;
            try
            {
                using var ask = new HttpRequestMessage(HttpMethod.Get, Api.Server + "/api/v1/live");
                ask.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
                ask.Headers.UserAgent.ParseAdd("OmnigraveNext/" + App.Version);
                using var answer = await Line.SendAsync(ask, HttpCompletionOption.ResponseHeadersRead, nap);
                if (answer.IsSuccessStatusCode)
                {
                    wait = 5000;
                    using var lines = new StreamReader(await answer.Content.ReadAsStreamAsync());
                    // A line that says nothing for this long is dead: a phone that slept, another network.
                    while (await lines.ReadLineAsync().WaitAsync(TimeSpan.FromMinutes(10), nap) is { } line) if (line.StartsWith("data:")) News.Enqueue(line[5..]);
                }
            }
            catch (Exception e) when (e is HttpRequestException or IOException or TimeoutException or OperationCanceledException) { }
            if (!nap.IsCancellationRequested) await Task.WhenAny(Task.Delay(wait + Random.Shared.Next(1000), nap));
            wait = nap.IsCancellationRequested ? 5000 : Math.Min(wait * 2, 300_000);
        }
    }

    public override void _Process(double delta)
    {
        string? last = null;
        while (News.TryDequeue(out var one)) last = one;
        if (last is null) return;
        string content;
        try { content = J.Parse(last)["content"].Str; } catch (System.Text.Json.JsonException) { return; }
        var first = _content == "";
        if (content == _content) return;
        _content = content;
        if (!first) Look();
    }

    /// <summary>Asks for the games again and tells what is new of them.</summary>
    static async void Look()
    {
        if (_asking || !Session.In) return;
        _asking = true;
        try
        {
            string asked;
            do
            {
                asked = _content;
                var had = Session.Games.ToDictionary(g => g["id"].Str);
                try { await Session.Refresh(); } catch (ApiError) { return; }
                foreach (var g in Session.Games)
                {
                    if (!had.TryGetValue(g["id"].Str, out var was)) continue;
                    var data = was["version"].Str != g["version"].Str || was["dataVersion"].Str != g["dataVersion"].Str;
                    var art = was["download"]["artVersion"].Str != g["download"]["artVersion"].Str;
                    if (data || art) Updated?.Invoke(g["id"].Str, data, art);
                }
            } while (asked != _content);
        }
        finally { _asking = false; }
    }
}
