using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Godot;

namespace Omnigrave;

/// <summary>The sign-in window on an iPhone or iPad: the system's own browser view on a sheet, called through the Objective-C runtime. Everything here runs on the main thread.</summary>
static unsafe class SiteWindowIos
{
    const string ObjC = "/usr/lib/libobjc.A.dylib";
    [StructLayout(LayoutKind.Sequential)] struct Box { public double X, Y, W, H; }

    [DllImport(ObjC)] static extern IntPtr objc_getClass(string name);
    [DllImport(ObjC)] static extern IntPtr sel_registerName(string name);
    [DllImport(ObjC)] static extern IntPtr objc_allocateClassPair(IntPtr parent, string name, nint extra);
    [DllImport(ObjC)] static extern void objc_registerClassPair(IntPtr made);
    [DllImport(ObjC)] static extern byte class_addMethod(IntPtr on, IntPtr name, IntPtr code, string types);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr Send(IntPtr on, IntPtr what);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr Send(IntPtr on, IntPtr what, IntPtr a);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr Send(IntPtr on, IntPtr what, IntPtr a, IntPtr b);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr Send(IntPtr on, IntPtr what, IntPtr a, IntPtr b, IntPtr c);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr SendFlag(IntPtr on, IntPtr what, IntPtr a, nint b, byte c);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern void SendShow(IntPtr on, IntPtr what, IntPtr a, byte b, IntPtr c);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern void SendHide(IntPtr on, IntPtr what, byte a, IntPtr b);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr SendBox(IntPtr on, IntPtr what, Box a, IntPtr b);

    static IntPtr S(string name) => sel_registerName(name);
    static IntPtr C(string type) => objc_getClass(type);
    static IntPtr New(string type) => Send(C(type), S("alloc"));
    static IntPtr Text(string s)
    {
        var utf8 = Marshal.StringToCoTaskMemUTF8(s);
        try { return Send(C("NSString"), S("stringWithUTF8String:"), utf8); } finally { Marshal.FreeCoTaskMem(utf8); }
    }
    static string Read(IntPtr s) => s == 0 ? "" : Marshal.PtrToStringUTF8(Send(s, S("UTF8String"))) ?? "";

    static TaskCompletionSource<string?>? _done;
    static string _host = "";
    static IntPtr _ear, _sheet, _listens;

    /// <summary>The object that hears the page, the Cancel button and a sheet that was pulled away.</summary>
    static IntPtr Ear()
    {
        if (_ear != 0) return _ear;
        var type = objc_allocateClassPair(C("NSObject"), "OmnigraveSignIn", 0);
        class_addMethod(type, S("userContentController:didReceiveScriptMessage:"), (IntPtr)(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, IntPtr, void>)&Told, "v@:@@");
        class_addMethod(type, S("cancel:"), (IntPtr)(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, void>)&Left, "v@:@");
        class_addMethod(type, S("presentationControllerDidDismiss:"), (IntPtr)(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, void>)&Left, "v@:@");
        objc_registerClassPair(type);
        return _ear = Send(Send(type, S("alloc")), S("init"));
    }

    public static Task<string?> Open(SiteWindow.Ask ask)
    {
        NativeLibrary.Load("/System/Library/Frameworks/WebKit.framework/WebKit");
        var top = (IntPtr)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);
        if (top == 0) throw new ApiError("window", "Sign-in window: not available on this device.", 0);
        while (Send(top, S("presentedViewController")) is var over && over != 0) top = over;
        (_done, _host) = (new(), ask.Host);

        // Nothing is kept: no cookies, no cache.
        var how = Send(New("WKWebViewConfiguration"), S("init"));
        Send(how, S("setWebsiteDataStore:"), Send(C("WKWebsiteDataStore"), S("nonPersistentDataStore")));
        _listens = Send(how, S("userContentController"));
        var script = SendFlag(New("WKUserScript"), S("initWithSource:injectionTime:forMainFrameOnly:"), Text(SiteWindow.Script(ask, "window.webkit.messageHandlers.omnigrave.postMessage(x)")), 0, 1);
        Send(_listens, S("addUserScript:"), script);
        Send(_listens, S("addScriptMessageHandler:name:"), Ear(), Text("omnigrave"));
        var view = SendBox(New("WKWebView"), S("initWithFrame:configuration:"), default, how);

        var page = Send(New("UIViewController"), S("init"));
        Send(page, S("setView:"), view);
        Send(page, S("setTitle:"), Text("Sign In · " + ask.Name));
        var cancel = Send(New("UIBarButtonItem"), S("initWithBarButtonSystemItem:target:action:"), 1, Ear(), S("cancel:"));
        Send(Send(page, S("navigationItem")), S("setLeftBarButtonItem:"), cancel);
        _sheet = Send(New("UINavigationController"), S("initWithRootViewController:"), page);
        Send(Send(_sheet, S("presentationController")), S("setDelegate:"), Ear());
        SendShow(top, S("presentViewController:animated:completion:"), _sheet, 1, 0);

        var url = Send(C("NSURL"), S("URLWithString:"), Text(ask.Page));
        Send(view, S("loadRequest:"), Send(C("NSURLRequest"), S("requestWithURL:"), url));
        // The sheet holds all of them now.
        foreach (var o in new[] { how, script, view, page, cancel }) Send(o, S("release"));
        return _done.Task;
    }

    /// <summary>What waits goes on in the next frame: nothing may be thrown into iOS.</summary>
    static void End(string? secret)
    {
        if (_sheet == 0) return;
        Send(_listens, S("removeScriptMessageHandlerForName:"), Text("omnigrave"));
        SendHide(_sheet, S("dismissViewControllerAnimated:completion:"), 1, 0);
        Send(_sheet, S("autorelease"));
        (_sheet, _listens) = (0, 0);
        Callable.From(() => _done?.TrySetResult(secret)).CallDeferred();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void Told(IntPtr self, IntPtr what, IntPtr from, IntPtr message)
    {
        if (Read(Send(Send(Send(message, S("frameInfo")), S("securityOrigin")), S("host"))) != _host) return;
        var body = Send(message, S("body"));
        if (Send(body, S("isKindOfClass:"), C("NSString")) is var text && (text & 0xFF) == 0) return;
        if (Read(body) is { Length: > 0 and <= 4096 } secret) End(secret);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void Left(IntPtr self, IntPtr what, IntPtr from) => End(null);
}
