using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;

namespace Omnigrave;

/// <summary>
/// A live line for lobbies and duels. It opens by itself and comes back after a break. `where` says what to open, with the word that lets us in;
/// while it says nothing the line rests.
/// </summary>
public sealed class PlayLine(Func<(string At, string Key)?> where)
{
    ClientWebSocket? _line;
    readonly ConcurrentQueue<(int Run, J? Said)> _in = new();
    readonly SemaphoreSlim _writing = new(1);
    readonly Dictionary<string, TaskCompletionSource<J>> _waiting = [];
    CancellationTokenSource? _stop;
    int _next, _run;
    volatile TaskCompletionSource _nudge = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The line is open and the other side has said welcome.</summary>
    public bool Open { get; private set; }
    public bool On => _stop is not null;

    public void Start()
    {
        if (_stop is not null) return;
        var stop = _stop = new();
        var run = ++_run;
        _ = Task.Run(() => Keep(run, stop.Token));
    }

    public void Stop()
    {
        if (_stop is null) return;
        _stop.Cancel(); _stop = null; _line?.Abort(); _line = null;
        _in.Enqueue((_run, null));
    }

    /// <summary>After a sleep the line only seems to be open: it is given up, and the next one opens at once.</summary>
    public void Wake() { if (_stop is null) return; _line?.Abort(); _nudge.TrySetResult(); }

    async Task Keep(int run, CancellationToken stop)
    {
        int wait = 500, failed = 0;
        while (!stop.IsCancellationRequested)
        {
            ClientWebSocket? mine = null;
            try
            {
                if (where() is { } to)
                {
                    using var line = mine = new ClientWebSocket();
                    line.Options.SetRequestHeader("Authorization", "Bearer " + to.Key);
                    line.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
                    line.Options.KeepAliveTimeout = TimeSpan.FromSeconds(10);
                    if (to.At.StartsWith("http://127.0.0.1")) line.Options.Proxy = null;
                    using (var late = CancellationTokenSource.CreateLinkedTokenSource(stop))
                    {
                        late.CancelAfter(10_000);
                        var opens = line.ConnectAsync(new(to.At.Replace("http", "ws")), late.Token);
                        if (await Task.WhenAny(opens, _nudge.Task) != opens) late.Cancel();
                        await opens;
                    }
                    stop.ThrowIfCancellationRequested();
                    _line = line;
                    await Write("hello", "", new Body { ["client"] = "OmnigraveNext " + App.Version });
                    wait = 500; failed = 0;
                    var buffer = new byte[64 * 1024];
                    var whole = new MemoryStream();
                    while (line.State == WebSocketState.Open)
                    {
                        var part = await line.ReceiveAsync(buffer.AsMemory(), stop);
                        if (part.MessageType == WebSocketMessageType.Close) break;
                        whole.Write(buffer, 0, part.Count);
                        if (!part.EndOfMessage) continue;
                        _in.Enqueue((run, J.Parse(whole.ToArray())));
                        whole = new MemoryStream();
                    }
                }
            }
            catch (Exception e) when (e is WebSocketException or IOException or OperationCanceledException or System.Text.Json.JsonException or ApiError) { }
            if (mine is not null) { Interlocked.CompareExchange(ref _line, null, mine); _in.Enqueue((run, null)); }
            if (stop.IsCancellationRequested) return;
            if (_nudge.Task.IsCompleted) wait = 500; else await Task.WhenAny(Task.Delay(wait + Random.Shared.Next(wait / 4), stop), _nudge.Task);
            if (_nudge.Task.IsCompleted) { _nudge = new(TaskCreationOptions.RunContinuationsAsynchronously); wait = 500; failed = 0; } else wait = Math.Min(wait * 2, ++failed < 15 ? 4_000 : 60_000);
        }
    }

    async Task Write(string type, string id, object? body)
    {
        var line = _line ?? throw new ApiError("offline", "Not connected", 0);
        var bytes = Encoding.UTF8.GetBytes(J.Text(new Body { ["v"] = 1, ["type"] = type, ["id"] = id, ["body"] = body ?? new Body() }));
        await _writing.WaitAsync();
        try { await line.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None); }
        catch (Exception e) when (e is WebSocketException or InvalidOperationException) { throw new ApiError("offline", "Not connected", 0); }
        finally { _writing.Release(); }
    }

    /// <summary>Sends a message and waits for its answer. Throws <see cref="ApiError"/> when the other side says no.</summary>
    public async Task<J> Ask(string type, Body? body = null)
    {
        // After a break the line is back in a moment: what was asked meanwhile waits for it.
        for (var i = 0; i < 60 && !Open && _stop is not null; i++) await Task.Delay(100);
        await Gate.Pass($"play {GetHashCode()} {type} {(body is null ? 0 : J.Text(body).GetHashCode())}");
        var id = (++_next).ToString();
        var got = new TaskCompletionSource<J>();
        _waiting[id] = got;
        try { await Write(type, id, body); return await got.Task.WaitAsync(TimeSpan.FromSeconds(20)); }
        catch (TimeoutException) { throw new ApiError("offline", "The server did not answer", 0); }
        finally { _waiting.Remove(id); }
    }

    internal void Pump(Action<string, J> got, Action<bool> online)
    {
        for (var i = 0; i < 64 && _in.TryDequeue(out var m); i++)
        {
            // What came before the line was stopped and started again.
            if (m.Run != _run) continue;
            if (m.Said is not { } j)
            {
                if (Open) { Open = false; online(false); }
                foreach (var w in _waiting.Values.ToList()) w.TrySetException(new ApiError("offline", "Not connected", 0));
                continue;
            }
            var (type, id, body) = (j["type"].Str, j["id"].Str, j["body"]);
            if (type == "welcome") { Open = true; online(true); }
            if (id != "" && _waiting.TryGetValue(id, out var ask))
            {
                if (type == "error") { ask.TrySetException(new ApiError(body["code"].Str, body["text"].Str, 400)); continue; }
                ask.TrySetResult(body);
            }
            got(type, body);
        }
    }
}

/// <summary>
/// The live lines for lobbies and duels: to the server (/api/v1/play), to the duels on this PC and to a host of the home network. Every message
/// comes to <see cref="Got"/> on the main thread, one at a time and in order. A room knows its line, so asking with a roomId goes to the right place.
/// </summary>
public static class Play
{
    public static readonly PlayLine Server = new(() => (Api.Server + "/api/v1/play", Api.Token ?? ""));
    public static readonly PlayLine Pc = new(() => LocalDuels.Base is { } at ? (at + "/api/v1/play", LocalDuels.Key) : null);
    public static readonly PlayLine Host = new(() => LocalDuels.Base is { } at && HomeNetwork.At is { } host ? ($"{at}/api/v1/play/lan?at={Api.Part(host)}", LocalDuels.Key) : null);
    public static readonly PlayLine[] Lines = [Server, Pc, Host];

    /// <summary>Type and body of each message: room.state, duel.view, duel.events, duel.prompt …</summary>
    public static event Action<string, J>? Got;
    /// <summary>A line opened or broke: <see cref="From"/> says which. Who has a room asks <see cref="Its"/>.</summary>
    public static event Action<bool>? Online;
    /// <summary>The line whose message is being handled.</summary>
    public static PlayLine From { get; private set; } = Server;

    // Rooms that are not on the server.
    static readonly Dictionary<string, PlayLine> Away = [];
    public static PlayLine Of(string room) => Away.GetValueOrDefault(room, Server);
    public static void Put(string room, PlayLine line) { if (line == Server) Away.Remove(room); else if (room != "") Away[room] = line; }
    public static bool Its(string room) => From == Of(room);

    /// <summary>The server's line is open.</summary>
    public static bool Open => Server.Open;
    public static bool OpenFor(string room) => Of(room).Open;

    public static void Start() => Server.Start();
    public static void Stop() { foreach (var l in Lines) l.Stop(); Away.Clear(); }
    public static void Wake() { foreach (var l in Lines) l.Wake(); }

    /// <summary>Sends a message to where its room is, or to the server, and waits for the answer. Throws <see cref="ApiError"/> when that says no.</summary>
    public static Task<J> Ask(string type, Body? body = null) => (body?.GetValueOrDefault("roomId") is string room ? Of(room) : Server).Ask(type, body);

    /// <summary>Called by the app once a frame.</summary>
    public static void Pump()
    {
        foreach (var line in Lines)
            line.Pump((type, body) =>
            {
                From = line;
                if (line != Server && type == "room.state") Put(body["roomId"].Str, line);
                Got?.Invoke(type, body);
            }, on => { From = line; Online?.Invoke(on); });
    }
}
