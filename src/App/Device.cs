using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Omnigrave;

/// <summary>What the app can learn about itself: memory in use and how its C# runs.</summary>
public static class Device
{
    const int TaskVmInfo = 22, FootprintAt = 144;
    static readonly IntPtr Task = OperatingSystem.IsIOS() ? OwnTask() : 0;

    public static string Runtime => $"{RuntimeInformation.FrameworkDescription} {(RuntimeFeature.IsDynamicCodeCompiled ? "JIT" : "Native")}";

    /// <summary>Bytes the system counts against this app, the number iOS uses when it decides to close one. 0 when unknown.</summary>
    public static unsafe long Memory()
    {
        if (OperatingSystem.IsIOS())
        {
            var info = stackalloc byte[1024];
            var count = 1024 / sizeof(int);
            return task_info((uint)Task, TaskVmInfo, info, ref count) == 0 ? *(long*)(info + FootprintAt) : 0;
        }
        if (!OperatingSystem.IsLinux()) return Environment.WorkingSet;
        var line = File.ReadLines("/proc/self/status").FirstOrDefault(l => l.StartsWith("VmRSS:"));
        return line is null ? 0 : long.Parse(line.AsSpan(6).Trim().TrimEnd("kB ").ToString(), CultureInfo.InvariantCulture) * 1024;
    }

    static unsafe IntPtr OwnTask() =>
        *(int*)NativeLibrary.GetExport(NativeLibrary.Load("/usr/lib/libSystem.dylib"), "mach_task_self_");

    [DllImport("/usr/lib/libSystem.dylib")]
    static extern unsafe int task_info(uint task, int flavor, byte* info, ref int count);
}
