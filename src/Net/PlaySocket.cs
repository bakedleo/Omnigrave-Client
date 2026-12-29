using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;

namespace Omnigrave;

/// <summary>
/// The live line to the server for lobbies and duels (/api/v1/play). It opens by itself, comes back after a break and hands every message
/// to <see cref="Got"/> on the main thread, one at a time and in order.
/// </summary>
public static class Play
{
    static ClientWebSocket? _line;
    static readonly ConcurrentQueue<J?> In = new();
    static readonly SemaphoreSlim Writing = new(1);
    static readonly Dictionary<string, TaskCompletionSource<J>> Waiting = [];
    static CancellationTokenSource? _stop;
    static int _next;

    /// <summary>Type and body of each message: room.state, duel.view, duel.events, duel.prompt …</summary>
    public static event Action<string, J>? Got;
    /// <summary>True when the line is open and the server has said welcome.</summary>
    public static event Action<bool>? Online;
    public static bool Open { get; private set; }

    public static void Start()
    {
        if (_stop is not null) return;
        _stop = new();
        _ = Task.Run(() => Keep(_stop.Token));
    }

    public static void Stop() { _stop?.Cancel(); _stop = null; _line?.Abort(); }

    static async Task Keep(CancellationToken stop)
    {
        var wait = 500;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var line = new ClientWebSocket();
                line.Options.SetRequestHeader("Authorization", "Bearer " + Api.Token);
                line.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
                await line.ConnectAsync(new(Api.Server.Replace("http", "ws") + "/api/v1/play"), stop);
                _line = line;
                await Write("hello", "", new Body { ["client"] = "OmnigraveNext " + App.Version });
                wait = 500;
                var buffer = new byte[64 * 1024];
                var whole = new MemoryStream();
                while (line.State == WebSocketState.Open)
                {
                    var part = await line.ReceiveAsync(buffer.AsMemory(), stop);
                    if (part.MessageType == WebSocketMessageType.Close) break;
                    whole.Write(buffer, 0, part.Count);
                    if (!part.EndOfMessage) continue;
                    In.Enqueue(J.Parse(whole.ToArray()));
                    whole = new MemoryStream();
                }
            }
            catch (Exception e) when (e is WebSocketException or IOException or OperationCanceledException or System.Text.Json.JsonException) { }
            _line = null;
            In.Enqueue(null);
            try { await Task.Delay(wait, stop); } catch (OperationCanceledException) { }
            wait = Math.Min(wait * 2, 15_000);
        }
    }

    static async Task Write(string type, string id, object? body)
    {
        var line = _line ?? throw new ApiError("offline", "Not connected", 0);
        var bytes = Encoding.UTF8.GetBytes(J.Text(new Body { ["v"] = 1, ["type"] = type, ["id"] = id, ["body"] = body ?? new Body() }));
        await Writing.WaitAsync();
        try { await line.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None); }
        catch (Exception e) when (e is WebSocketException or InvalidOperationException) { throw new ApiError("offline", "Not connected", 0); }
        finally { Writing.Release(); }
    }

    /// <summary>Sends a message and waits for its answer. Throws <see cref="ApiError"/> when the server says no.</summary>
    public static async Task<J> Ask(string type, Body? body = null)
    {
        var id = (++_next).ToString();
        var got = new TaskCompletionSource<J>();
        Waiting[id] = got;
        try { await Write(type, id, body); return await got.Task.WaitAsync(TimeSpan.FromSeconds(20)); }
        catch (TimeoutException) { throw new ApiError("offline", "The server did not answer", 0); }
        finally { Waiting.Remove(id); }
    }

    /// <summary>Called by the app once a frame.</summary>
    public static void Pump()
    {
        for (var i = 0; i < 64 && In.TryDequeue(out var m); i++)
        {
            if (m is not { } j)
            {
                if (Open) { Open = false; Online?.Invoke(false); }
                foreach (var w in Waiting.Values.ToList()) w.TrySetException(new ApiError("offline", "Not connected", 0));
                continue;
            }
            var (type, id, body) = (j["type"].Str, j["id"].Str, j["body"]);
            if (type == "welcome") { Open = true; Online?.Invoke(true); }
            if (id != "" && Waiting.TryGetValue(id, out var ask))
            {
                if (type == "error") { ask.TrySetException(new ApiError(body["code"].Str, body["text"].Str, 400)); continue; }
                ask.TrySetResult(body);
            }
            Got?.Invoke(type, body);
        }
    }
}
