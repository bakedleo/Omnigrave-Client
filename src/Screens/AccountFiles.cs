using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Godot;

namespace Omnigrave.Screens;

/// <summary>Files of the player: the system's own windows to save one, open one or choose a picture. For tries `--file=PATH` answers instead of a window.</summary>
public static class AccountFiles
{
    static string? Try => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--file="))?[7..];

    /// <summary>Saves bytes where the player says. On an iPhone or iPad the share sheet offers it to Files, mail and so on.</summary>
    public static async Task Save(string name, byte[] bytes)
    {
        if (OperatingSystem.IsIOS())
        {
            var file = Path.Combine(Path.GetTempPath(), name);
            await File.WriteAllBytesAsync(file, bytes);
            IosFiles.Share(file);
            return;
        }
        if (Try is { } at) { await File.WriteAllBytesAsync(at, bytes); App.Say("Saved to " + at); return; }
        if (await Show(true, name, []) is not { } path) return;
        try { await File.WriteAllBytesAsync(path, bytes); App.Say("Saved to " + path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Say("The file can't be saved there.", true); }
    }

    /// <summary>Lets the player open a file no larger than `most`. Null when they closed the window.</summary>
    public static async Task<byte[]?> Open(string[] filters, long most)
    {
        var path = Try ?? (OperatingSystem.IsIOS() ? await IosFiles.Open() : await Show(false, "", filters));
        return path is null ? null : await Read(path, most);
    }

    /// <summary>Lets the player choose a picture: a file, or on an iPhone or iPad one of their photos.</summary>
    public static async Task<byte[]?> Picture()
    {
        if (Try is null && OperatingSystem.IsIOS()) return await IosFiles.Photo();
        return await Open(["*.png,*.jpg,*.jpeg,*.webp;Pictures;image/png,image/jpeg,image/webp"], 60 << 20);
    }

    static async Task<byte[]> Read(string path, long most)
    {
        try
        {
            if (new FileInfo(path).Length > most) throw new ApiError("file_large", "The file is too large.", 0);
            return await File.ReadAllBytesAsync(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new ApiError("file", "The file can't be opened.", 0); }
    }

    static Task<string?> Show(bool save, string name, string[] filters)
    {
        var done = new TaskCompletionSource<string?>();
        var start = OS.GetSystemDir(OS.SystemDir.Downloads);
        if (DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
        {
            var bad = DisplayServer.FileDialogShow(save ? "Save File" : "Open File", start, name, false, save ? DisplayServer.FileDialogMode.SaveFile : DisplayServer.FileDialogMode.OpenFile, filters,
                Callable.From((bool ok, string[] paths, int _) => { Callable.From(() => done.TrySetResult(ok && paths.Length > 0 ? paths[0] : null)).CallDeferred(); }));
            if (bad == Error.Ok) return done.Task;
        }
        // A system without such a window gets Godot's.
        var d = new FileDialog { FileMode = save ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile, Access = FileDialog.AccessEnum.Filesystem, CurrentDir = start, CurrentFile = name, Filters = filters, UseNativeDialog = false };
        d.FileSelected += p => { done.TrySetResult(p); d.QueueFree(); };
        d.Canceled += () => { done.TrySetResult(null); d.QueueFree(); };
        App.It.AddChild(d);
        d.PopupCentered(new((int)Math.Min(760, App.It.Size.X - 32), (int)Math.Min(520, App.It.Size.Y - 32)));
        return done.Task;
    }

    /// <summary>A PNG, JPEG or WebP the right way up, also when the camera was held sideways. Null when it is none.</summary>
    public static Image? Upright(byte[] b)
    {
        if (b.Length < 12) return null;
        var image = new Image();
        var bad = b[0] == 0xFF ? image.LoadJpgFromBuffer(b) : b[0] == 0x89 ? image.LoadPngFromBuffer(b) : b[0] == 'R' && b[8] == 'W' ? image.LoadWebpFromBuffer(b) : Error.FileUnrecognized;
        if (bad != Error.Ok || image.IsEmpty()) return null;
        switch (Turned(b))
        {
            case 2: image.FlipX(); break;
            case 3: image.Rotate180(); break;
            case 4: image.FlipY(); break;
            case 5: image.Rotate90(ClockDirection.Clockwise); image.FlipX(); break;
            case 6: image.Rotate90(ClockDirection.Clockwise); break;
            case 7: image.Rotate90(ClockDirection.Counterclockwise); image.FlipX(); break;
            case 8: image.Rotate90(ClockDirection.Counterclockwise); break;
        }
        return image;
    }

    /// <summary>The middle square of a picture as WebP, `size` wide. Drawing it anew also leaves out what a camera writes into its files.</summary>
    public static byte[]? Square(byte[] b, int size = 256)
    {
        if (Upright(b) is not { } image) return null;
        int w = image.GetWidth(), h = image.GetHeight(), side = Math.Min(w, h);
        image = image.GetRegion(new((w - side) / 2, (h - side) / 2, side, side));
        image.Resize(size, size, Image.Interpolation.Lanczos);
        return image.SaveWebpToBuffer(true, .88f);
    }

    /// <summary>How a camera was held, from a JPEG's Exif: 1 is upright.</summary>
    static int Turned(byte[] b)
    {
        for (var at = 2; b[0] == 0xFF && at + 18 < b.Length && b[at] == 0xFF && b[at + 1] != 0xDA; at += 2 + (b[at + 2] << 8 | b[at + 3]))
        {
            if (b[at + 1] != 0xE1 || b[at + 4] != 'E' || b[at + 5] != 'x') continue;
            var tiff = at + 10;
            var little = b[tiff] == 'I';
            int Two(int i) => i + 1 >= b.Length || i < 0 ? 0 : little ? b[i] | b[i + 1] << 8 : b[i] << 8 | b[i + 1];
            int Four(int i) => little ? Two(i) | Two(i + 2) << 16 : Two(i) << 16 | Two(i + 2);
            var list = tiff + Four(tiff + 4);
            for (int i = 0, n = Two(list); i < n; i++) if (Two(list + 2 + i * 12) == 0x112) return Two(list + 10 + i * 12);
            return 1;
        }
        return 1;
    }
}

/// <summary>The windows of iOS that Godot has no door to, called through the Objective-C runtime. Everything here runs on the main thread.</summary>
static unsafe class IosFiles
{
    const string ObjC = "/usr/lib/libobjc.A.dylib", Kit = "/System/Library/Frameworks/UIKit.framework/UIKit";
    [StructLayout(LayoutKind.Sequential)] struct Box { public double X, Y, W, H; }

    [DllImport(ObjC)] static extern IntPtr objc_getClass(string name);
    [DllImport(ObjC)] static extern IntPtr sel_registerName(string name);
    [DllImport(ObjC)] static extern IntPtr objc_allocateClassPair(IntPtr parent, string name, nint extra);
    [DllImport(ObjC)] static extern void objc_registerClassPair(IntPtr made);
    [DllImport(ObjC)] static extern byte class_addMethod(IntPtr on, IntPtr name, IntPtr code, string types);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr Send(IntPtr on, IntPtr what);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr Send(IntPtr on, IntPtr what, IntPtr a);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr Send(IntPtr on, IntPtr what, IntPtr a, IntPtr b);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr SendFlag(IntPtr on, IntPtr what, IntPtr a, byte b);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern void SendFlagThen(IntPtr on, IntPtr what, IntPtr a, byte b, IntPtr c);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern void SendOnlyFlag(IntPtr on, IntPtr what, byte a, IntPtr b);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern void SendBox(IntPtr on, IntPtr what, Box a);
    [DllImport(Kit)] static extern IntPtr UIImageJPEGRepresentation(IntPtr image, double quality);

    static IntPtr S(string name) => sel_registerName(name);
    static IntPtr New(string type) => Send(objc_getClass(type), S("alloc"));
    static IntPtr Text(string s)
    {
        var utf8 = Marshal.StringToCoTaskMemUTF8(s);
        try { return Send(objc_getClass("NSString"), S("stringWithUTF8String:"), utf8); } finally { Marshal.FreeCoTaskMem(utf8); }
    }
    static IntPtr List(IntPtr one) => Send(objc_getClass("NSArray"), S("arrayWithObject:"), one);

    static void Present(IntPtr window)
    {
        var top = (IntPtr)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);
        if (top == 0 || window == 0) throw new ApiError("window", "Not available on this device.", 0);
        while (Send(top, S("presentedViewController")) is var over && over != 0) top = over;
        // An iPad hangs some windows from a place on the screen and insists on being told one.
        var bubble = Send(window, S("popoverPresentationController"));
        if (bubble != 0)
        {
            Send(bubble, S("setSourceView:"), Send(top, S("view")));
            SendBox(bubble, S("setSourceRect:"), new Box { X = App.It.Size.X / 2, Y = App.It.Size.Y / 2, W = 1, H = 1 });
            Send(bubble, S("setPermittedArrowDirections:"), 0);
        }
        SendFlagThen(top, S("presentViewController:animated:completion:"), window, 1, 0);
    }

    public static void Share(string file)
    {
        var url = Send(objc_getClass("NSURL"), S("fileURLWithPath:"), Text(file));
        Present(Send(New("UIActivityViewController"), S("initWithActivityItems:applicationActivities:"), List(url), 0));
    }

    static TaskCompletionSource<string?>? _file;
    static TaskCompletionSource<byte[]?>? _photo;
    static IntPtr _ear;

    /// <summary>The object that hears what was picked.</summary>
    static IntPtr Ear()
    {
        if (_ear != 0) return _ear;
        var type = objc_allocateClassPair(objc_getClass("NSObject"), "OmnigravePicked", 0);
        class_addMethod(type, S("documentPicker:didPickDocumentsAtURLs:"), (IntPtr)(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, IntPtr, void>)&FilePicked, "v@:@@");
        class_addMethod(type, S("documentPickerWasCancelled:"), (IntPtr)(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, void>)&FileLeft, "v@:@");
        class_addMethod(type, S("imagePickerController:didFinishPickingMediaWithInfo:"), (IntPtr)(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, IntPtr, void>)&PhotoPicked, "v@:@@");
        class_addMethod(type, S("imagePickerControllerDidCancel:"), (IntPtr)(delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, void>)&PhotoLeft, "v@:@");
        objc_registerClassPair(type);
        return _ear = Send(Send(type, S("alloc")), S("init"));
    }

    public static Task<string?> Open()
    {
        NativeLibrary.Load("/System/Library/Frameworks/UniformTypeIdentifiers.framework/UniformTypeIdentifiers");
        _file?.TrySetResult(null);
        _file = new();
        var kind = Send(objc_getClass("UTType"), S("typeWithIdentifier:"), Text("public.data"));
        var window = SendFlag(New("UIDocumentPickerViewController"), S("initForOpeningContentTypes:asCopy:"), List(kind), 1);
        Send(window, S("setDelegate:"), Ear());
        try { Present(window); } catch (ApiError) { _file = null; throw; }
        return _file.Task;
    }

    public static Task<byte[]?> Photo()
    {
        _photo?.TrySetResult(null);
        _photo = new();
        var window = Send(New("UIImagePickerController"), S("init"));
        Send(window, S("setSourceType:"), 0);
        Send(window, S("setDelegate:"), Ear());
        try { Present(window); } catch (ApiError) { _photo = null; throw; }
        return _photo.Task;
    }

    // What waits goes on in the next frame: nothing may be thrown into iOS.
    static void Later(Action then) => Callable.From(then).CallDeferred();

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void FilePicked(IntPtr self, IntPtr what, IntPtr window, IntPtr urls)
    {
        var url = Send(urls, S("firstObject"));
        var path = url == 0 ? null : Marshal.PtrToStringUTF8(Send(Send(url, S("path")), S("UTF8String")));
        Later(() => _file?.TrySetResult(path));
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void FileLeft(IntPtr self, IntPtr what, IntPtr window) => Later(() => _file?.TrySetResult(null));

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void PhotoPicked(IntPtr self, IntPtr what, IntPtr window, IntPtr info)
    {
        byte[]? bytes = null;
        var image = Send(info, S("objectForKey:"), Text("UIImagePickerControllerOriginalImage"));
        var data = image == 0 ? 0 : UIImageJPEGRepresentation(image, .92);
        if (data != 0)
        {
            bytes = new byte[(int)Send(data, S("length"))];
            Marshal.Copy(Send(data, S("bytes")), bytes, 0, bytes.Length);
        }
        SendOnlyFlag(window, S("dismissViewControllerAnimated:completion:"), 1, 0);
        Later(() => _photo?.TrySetResult(bytes));
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void PhotoLeft(IntPtr self, IntPtr what, IntPtr window)
    {
        SendOnlyFlag(window, S("dismissViewControllerAnimated:completion:"), 1, 0);
        Later(() => _photo?.TrySetResult(null));
    }
}
