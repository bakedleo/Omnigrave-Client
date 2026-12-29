using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using Godot;

namespace Omnigrave.Screens;

public sealed class Friend
{
    public string Name = "", State = "offline", Game = "", Picture = "";
    public int Unread;
    /// <summary>In a duel first, then lobbies, online, away, offline.</summary>
    public int Rank => State switch { "duel" => 0, "lobby" => 1, "online" => 2, "away" => 3, _ => 4 };
}

/// <summary>Friends, how they are, and messages with them, over an open line to the server (/api/v1/social).</summary>
public static class FriendsLine
{
    public static readonly List<Friend> Friends = [];
    public static readonly List<string> Incoming = [], Outgoing = [], Blocked = [];
    /// <summary>Messages with each friend (name in lower case), loaded when the chat first opens: id, from, text, at.</summary>
    public static readonly Dictionary<string, List<J>> Chats = [];
    public static bool Connected { get; private set; }
    /// <summary>Friends see this player as offline.</summary>
    public static bool Hidden { get; private set; }
    /// <summary>The friend whose chat is open.</summary>
    public static string? Open;
    /// <summary>Whether the open chat is on screen, so that its messages count as read.</summary>
    public static Func<bool> Looking = () => false;

    /// <summary>The list, a state or a number changed.</summary>
    public static event Action? Changed;
    /// <summary>The chat with this friend has new lines.</summary>
    public static event Action<string>? Said;

    public static int Online => Friends.Count(f => f.State != "offline");
    public static int Unread => Friends.Sum(f => f.Unread);
    public static Friend? Find(string name) => name == "" ? null : Friends.Find(f => Same(f.Name, name));
    public static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    static string Key(string name) => name.ToLowerInvariant();

    static readonly ConcurrentQueue<(int Run, J? Message)> In = new();
    static CancellationTokenSource? _stop;
    static ClientWebSocket? _line;
    static int _run;
    static bool _away, _missed;

    public static void Start()
    {
        if (_stop is not null) return;
        _stop = new();
        var (run, stop) = (++_run, _stop.Token);
        _ = Task.Run(() => Keep(run, stop));
    }

    public static void Stop()
    {
        _stop?.Cancel(); _stop = null; _run++; _line?.Abort(); _line = null;
        Friends.Clear(); Incoming.Clear(); Outgoing.Clear(); Blocked.Clear(); Chats.Clear();
        Connected = Hidden = false; Open = null;
        Changed?.Invoke();
    }

    /// <summary>Opens the line anew, after the device slept: what it missed comes with the list.</summary>
    public static void Again() { if (_stop is null) return; _line?.Abort(); }

    static async Task Keep(int run, CancellationToken stop)
    {
        var wait = 1000;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var line = new ClientWebSocket();
                line.Options.SetRequestHeader("Authorization", "Bearer " + Api.Token);
                line.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
                await line.ConnectAsync(new(Api.Server.Replace("http", "ws") + "/api/v1/social"), stop);
                _line = line;
                wait = 1000;
                if (_away) await Tell(line, true);
                var buffer = new byte[16 * 1024];
                var whole = new MemoryStream();
                while (line.State == WebSocketState.Open)
                {
                    var part = await line.ReceiveAsync(buffer.AsMemory(), stop);
                    if (part.MessageType == WebSocketMessageType.Close) break;
                    whole.Write(buffer, 0, part.Count);
                    if (!part.EndOfMessage) continue;
                    In.Enqueue((run, J.Parse(whole.ToArray())));
                    whole = new MemoryStream();
                }
            }
            catch (Exception e) when (e is WebSocketException or IOException or OperationCanceledException or ObjectDisposedException or System.Text.Json.JsonException) { }
            In.Enqueue((run, null));
            try { await Task.Delay(wait, stop); } catch (OperationCanceledException) { }
            wait = Math.Min(wait * 2, 30_000);
        }
    }

    static Task Tell(ClientWebSocket line, bool away) => line.SendAsync(Encoding.UTF8.GetBytes(J.Text(new Body { ["type"] = "away", ["away"] = away })), WebSocketMessageType.Text, true, CancellationToken.None);

    /// <summary>Whether the player is away: nothing touched for a while, or the app is out of sight.</summary>
    public static async void Away(bool away)
    {
        if (away == _away) return;
        _away = away;
        try { if (_line is { State: WebSocketState.Open } line) await Tell(line, away); } catch (Exception e) when (e is WebSocketException or ObjectDisposedException or InvalidOperationException) { }
    }

    /// <summary>Called once a frame.</summary>
    public static void Pump()
    {
        while (In.TryDequeue(out var got))
        {
            if (got.Run != _run) continue;
            if (got.Message is not { } m) { if (Connected) { Connected = false; Changed?.Invoke(); } _missed = true; continue; }
            Connected = true;
            Take(m);
        }
    }

    static void Take(J m)
    {
        switch (m["type"].Str)
        {
            case "friends":
                Friends.Clear();
                foreach (var f in m["friends"]) Friends.Add(new() { Name = f["name"].Str, State = f["state"].Or("offline"), Game = f["game"].Str, Unread = f["unread"].Int, Picture = f["picture"].Str });
                Names(Incoming, m["incoming"]); Names(Outgoing, m["outgoing"]);
                Blocked.Clear(); Blocked.AddRange(m["blocked"].Strings);
                Hidden = m["hidden"].Bool;
                if (Open is not null && Find(Open) is null) Open = null;
                // The line was down: what friends wrote meanwhile never came over it.
                if (_missed) { _missed = false; Chats.Clear(); if (Open is { } on && Looking()) App.Try(() => Load(on)); }
                Changed?.Invoke();
                break;
            case "hidden": Hidden = m["hidden"].Bool; Changed?.Invoke(); break;
            case "presence":
                if (Find(m["name"].Str) is { } who) { who.State = m["state"].Str; who.Game = m["game"].Str; Changed?.Invoke(); }
                break;
            case "chat":
                var (name, line) = (m["with"].Str, m["line"]);
                Add(name, line);
                if (Find(name) is { } from && line["from"].Str != Session.Name)
                {
                    if (Open is not null && Same(Open, name) && Looking()) Quiet(() => Api.Post("/me/chat/read", new Body { ["name"] = name }));
                    else { from.Unread++; var text = line["text"].Str; App.Say($"{line["from"].Str}: {(text.Length > 60 ? text[..60] + "…" : text)}"); Changed?.Invoke(); }
                }
                break;
        }
    }

    static void Names(List<string> to, J from) { to.Clear(); to.AddRange(from.Select(r => r["name"].Str)); }
    static async void Quiet(Func<Task> work) { try { await work(); } catch (ApiError) { } }

    static bool Add(string name, J line)
    {
        if (!Chats.TryGetValue(Key(name), out var lines)) return false;
        if (lines.All(l => l["id"].Long != line["id"].Long)) lines.Add(line);
        Said?.Invoke(name);
        return true;
    }

    /// <summary>The latest messages with a friend. The server marks them read.</summary>
    static async Task Load(string name)
    {
        var got = (await Api.Post("/me/chat/history", new Body { ["name"] = name }))["lines"].ToList();
        var last = got.Count > 0 ? got[^1]["id"].Long : 0;
        if (Chats.TryGetValue(Key(name), out var had)) got.AddRange(had.Where(l => l["id"].Long > last));
        Chats[Key(name)] = got;
        if (Find(name) is { } f) f.Unread = 0;
        Changed?.Invoke();
        Said?.Invoke(name);
    }

    public static async Task OpenChat(string name)
    {
        Open = name;
        Changed?.Invoke();
        if (!Chats.ContainsKey(Key(name))) { await Load(name); return; }
        if (Find(name) is { Unread: > 0 } f) { f.Unread = 0; Changed?.Invoke(); await Api.Post("/me/chat/read", new Body { ["name"] = name }); }
    }

    /// <summary>The open chat came back on screen.</summary>
    public static void LookAgain() { if (Open is { } name && Looking() && (!Chats.ContainsKey(Key(name)) || Find(name) is { Unread: > 0 })) App.Try(() => OpenChat(name)); }

    public static async Task Send(string name, string text)
    {
        var line = await Api.Post("/me/chat/send", new Body { ["name"] = name, ["text"] = text });
        if (!Add(name, line)) await Load(name);
    }

    /// <summary>ask, accept, decline, block, unblock or remove.</summary>
    public static Task Friendship(string what, string name) => Api.Post("/me/friends/" + what, new Body { ["name"] = name });
}
