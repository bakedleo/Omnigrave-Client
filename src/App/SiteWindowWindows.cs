#if GODOT_WINDOWS
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;

namespace Omnigrave;

/// <summary>The sign-in window on Windows: a plain window with the system's own browser (WebView2) in it, on a thread of its own, so that neither it nor the game holds the other up.</summary>
sealed class SiteWindowWindows : SynchronizationContext
{
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate nint Proc(IntPtr window, uint what, nint w, nint l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Class { public int Size; public uint Style; public IntPtr Proc; public int A, B; public IntPtr Module, Icon, Cursor, Brush; public string? Menu; public string Name; public IntPtr Small; }
    [StructLayout(LayoutKind.Sequential)] struct Message { public IntPtr Window; public uint What; public nint W, L; public uint Time; public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct Screen { public int Size; public Box All, Work; public uint Flags; }

    const string User = "user32.dll";
    [DllImport(User, CharSet = CharSet.Unicode)] static extern ushort RegisterClassExW(ref Class c);
    [DllImport(User, CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowExW(uint more, string type, string title, uint style, int x, int y, int w, int h, IntPtr over, IntPtr menu, IntPtr module, IntPtr with);
    [DllImport(User)] static extern nint DefWindowProcW(IntPtr window, uint what, nint w, nint l);
    [DllImport(User)] static extern int GetMessageW(out Message m, IntPtr window, uint from, uint to);
    [DllImport(User)] static extern bool TranslateMessage(ref Message m);
    [DllImport(User)] static extern nint DispatchMessageW(ref Message m);
    [DllImport(User)] static extern bool PostMessageW(IntPtr window, uint what, nint w, nint l);
    [DllImport(User)] static extern nint SendMessageTimeoutW(IntPtr window, uint what, nint w, nint l, uint how, uint ms, out nint answer);
    [DllImport(User)] static extern void PostQuitMessage(int code);
    [DllImport(User)] static extern bool DestroyWindow(IntPtr window);
    [DllImport(User)] static extern bool ShowWindow(IntPtr window, int how);
    [DllImport(User)] static extern bool IsIconic(IntPtr window);
    [DllImport(User)] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport(User)] static extern bool GetClientRect(IntPtr window, out Box box);
    [DllImport(User)] static extern bool GetWindowRect(IntPtr window, out Box box);
    [DllImport(User)] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint how);
    [DllImport(User)] static extern uint GetDpiForWindow(IntPtr window);
    [DllImport(User)] static extern IntPtr MonitorFromWindow(IntPtr window, uint how);
    [DllImport(User)] static extern bool GetMonitorInfoW(IntPtr screen, ref Screen info);
    [DllImport(User)] static extern IntPtr LoadCursorW(IntPtr module, nint name);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string? name);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);

    const uint Run = 0x8001;
    static readonly Proc Hears = Hear;
    static bool _known;
    static SiteWindowWindows? _now;

    readonly ConcurrentQueue<(SendOrPostCallback Do, object? With)> _due = new();
    readonly TaskCompletionSource<string?> _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IntPtr _window;
    CoreWebView2Controller? _view;

    public static Task<string?> Open(SiteWindow.Ask ask, IntPtr app, string data, string program)
    {
        var it = new SiteWindowWindows();
        var thread = new Thread(() => it.Live(ask, app, data, program)) { IsBackground = true, Name = "sign in" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return it._done.Task;
    }

    public static void Front() { if (_now is { _window: var w and not 0 }) { if (IsIconic(w)) ShowWindow(w, 9); SetForegroundWindow(w); } }

    public override void Post(SendOrPostCallback then, object? with) { _due.Enqueue((then, with)); PostMessageW(_window, Run, 0, 0); }

    void Live(SiteWindow.Ask ask, IntPtr app, string data, string program)
    {
        try
        {
            SetSynchronizationContext(this);
            _now = this;
            _window = Make("Sign In · " + ask.Name, app);
            Begin(ask, data, program);
            while (GetMessageW(out var m, 0, 0, 0) > 0) { TranslateMessage(ref m); DispatchMessageW(ref m); }
        }
        catch (Exception e) { Fail(e); }
        finally { _now = null; _done.TrySetResult(null); }
    }

    void Fail(Exception e)
    {
        _done.TrySetException(e is WebView2RuntimeNotFoundException
            ? new ApiError("window", "Sign-in window: Windows lacks Microsoft Edge WebView2. Install it, then try again.", 0)
            : new ApiError("window", $"Sign-in window: it can't be opened ({e.Message}).", 0));
        if (_window != 0) DestroyWindow(_window);
    }

    void Answer(string secret) { _done.TrySetResult(secret); DestroyWindow(_window); }

    static IntPtr Make(string title, IntPtr app)
    {
        var module = GetModuleHandleW(null);
        nint large = 0, small = 0;
        if (app != 0) { SendMessageTimeoutW(app, 0x7F, 1, 0, 2, 200, out large); SendMessageTimeoutW(app, 0x7F, 0, 0, 2, 200, out small); }
        if (!_known)
        {
            var c = new Class { Size = Marshal.SizeOf<Class>(), Proc = Marshal.GetFunctionPointerForDelegate(Hears), Module = module, Icon = large, Small = small, Cursor = LoadCursorW(0, 32512), Name = "OmnigraveSignIn" };
            if (RegisterClassExW(ref c) == 0) throw new InvalidOperationException("no window class");
            _known = true;
        }
        // In the middle of the app, 680 x 860 at the screen's own scale, and never larger than the screen.
        var screen = new Screen { Size = Marshal.SizeOf<Screen>() };
        GetMonitorInfoW(MonitorFromWindow(app, 1), ref screen);
        var by = app == 0 ? 1 : Math.Max(96, GetDpiForWindow(app)) / 96f;
        if (app == 0 || !GetWindowRect(app, out var over) || IsIconic(app)) over = screen.Work;
        int w = Math.Min((int)(680 * by), screen.Work.R - screen.Work.L), h = Math.Min((int)(860 * by), screen.Work.B - screen.Work.T);
        int x = Math.Clamp((over.L + over.R - w) / 2, screen.Work.L, screen.Work.R - w), y = Math.Clamp((over.T + over.B - h) / 2, screen.Work.T, screen.Work.B - h);
        var window = CreateWindowExW(0, "OmnigraveSignIn", title, 0x00CF0000, x, y, w, h, 0, 0, module, 0);
        if (window == 0) throw new InvalidOperationException("error " + Marshal.GetLastWin32Error());
        var dark = 1;
        DwmSetWindowAttribute(window, 20, ref dark, 4);
        ShowWindow(window, 5);
        SetForegroundWindow(window);
        return window;
    }

    async void Begin(SiteWindow.Ask ask, string data, string program)
    {
        try
        {
            // An exported app has its libraries in a folder beside the program.
            var loader = new[] { AppContext.BaseDirectory, program }.Concat(Directory.Exists(program) ? Directory.GetDirectories(program, "data_*") : []).FirstOrDefault(d => d != "" && File.Exists(Path.Combine(d, "WebView2Loader.dll")));
            if (loader is not null) try { CoreWebView2Environment.SetLoaderDllFolderPath(loader); } catch (InvalidOperationException) { /* it is loaded since the last time */ }
            var env = await CoreWebView2Environment.CreateAsync(null, data, new CoreWebView2EnvironmentOptions());
            if (_done.Task.IsCompleted) return;
            var how = env.CreateCoreWebView2ControllerOptions();
            how.IsInPrivateModeEnabled = true;
            var view = await env.CreateCoreWebView2ControllerAsync(_window, how);
            if (_done.Task.IsCompleted) { view.Close(); return; }
            _view = view;
            Fit();
            var web = view.CoreWebView2;
            web.Settings.AreDevToolsEnabled = false;
            web.Settings.IsStatusBarEnabled = false;
            web.Settings.IsPasswordAutosaveEnabled = false;
            web.Settings.IsGeneralAutofillEnabled = false;
            web.NavigationStarting += (_, e) => e.Cancel = !Fine(e.Uri);
            // A site may sign in through a window of its own.
            web.NewWindowRequested += (_, e) => e.Handled = !Fine(e.Uri);
            web.WebMessageReceived += (_, e) =>
            {
                if (Uri.TryCreate(e.Source, UriKind.Absolute, out var from) && from.Scheme == "https" && from.Host == ask.Host && e.TryGetWebMessageAsString() is { Length: > 0 and <= 4096 } secret)
                    Post(_ => Answer(secret), null);
            };
            await web.AddScriptToExecuteOnDocumentCreatedAsync(SiteWindow.Script(ask, "window.chrome.webview.postMessage(x)"));
            if (_done.Task.IsCompleted) return;
            web.Navigate(ask.Page);
            view.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
        }
        catch (Exception e) { if (!_done.Task.IsCompleted) Fail(e); }
    }

    static bool Fine(string to) => to.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || to.StartsWith("about:", StringComparison.OrdinalIgnoreCase);

    void Fit() { if (_view is not null && GetClientRect(_window, out var r)) _view.Bounds = new(0, 0, Math.Max(1, r.R), Math.Max(1, r.B)); }

    static nint Hear(IntPtr window, uint what, nint w, nint l)
    {
        if (_now is { } it && (it._window == window || it._window == 0))
        {
            try
            {
                switch (what)
                {
                    case Run: while (it._due.TryDequeue(out var d)) d.Do(d.With); return 0;
                    case 0x0005: it.Fit(); break; // size
                    case 0x0003: it._view?.NotifyParentWindowPositionChanged(); break; // moved
                    case 0x0007: it._view?.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); return 0; // focus
                    case 0x02E0: // another scale
                        var to = Marshal.PtrToStructure<Box>(l);
                        SetWindowPos(window, 0, to.L, to.T, to.R - to.L, to.B - to.T, 0x14);
                        return 0;
                    case 0x0002: // gone
                        var view = it._view;
                        it._view = null;
                        it._done.TrySetResult(null);
                        view?.Close();
                        PostQuitMessage(0);
                        return 0;
                }
            }
            // Nothing may be thrown into Windows.
            catch (Exception e) { it._done.TrySetException(new ApiError("window", $"Sign-in window: {e.Message}", 0)); }
        }
        return DefWindowProcW(window, what, w, l);
    }
}
#endif
