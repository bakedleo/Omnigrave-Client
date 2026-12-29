using System.Collections.Concurrent;
using Godot;

namespace Omnigrave;

/// <summary>Shader files with switches: Shaders.Get("paint", "cull_back", "MAP", "SWAY") is shaders/paint.gdshaderinc with those words defined.</summary>
public static class Shaders
{
    static readonly ConcurrentDictionary<string, Shader> Made = new();

    public static Shader Get(string file, string modes, params string[] defines) => Get(file, modes, "", defines);

    /// <summary>`own`: a file under shaders/ that comes before it and gives it a function of its own, such as paint's surface().</summary>
    public static Shader Get(string file, string modes, string own, string[] defines)
    {
        Array.Sort(defines, StringComparer.Ordinal);
        return Made.GetOrAdd($"{file}|{modes}|{string.Join(' ', defines)}|{own}", _ => new Shader
        {
            Code = $"shader_type spatial;\nrender_mode {modes};\n" + string.Concat(defines.Select(d => $"#define {d.Replace('=', ' ')}\n")) + (own == "" ? "" : $"#include \"res://shaders/{own}.gdshaderinc\"\n") + $"#include \"res://shaders/{file}.gdshaderinc\"\n"
        });
    }

    /// <summary>A whole shader file: "flame" or "arenas/pearlwater_sea".</summary>
    public static Shader File(string file) => Made.GetOrAdd(file, f => GD.Load<Shader>($"res://shaders/{f}.gdshader"));
}
