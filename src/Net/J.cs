using System.Collections;
using System.Globalization;
using System.Text.Json;
using Godot;

namespace Omnigrave;

/// <summary>A piece of JSON that is read without reflection (iOS compiles ahead of time) and never throws: what is missing reads as empty.</summary>
public readonly struct J : IEnumerable<J>
{
    readonly JsonElement _e;
    readonly bool _set;
    J(JsonElement e) { _e = e; _set = e.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null); }

    public static readonly J Empty = default;
    public static J Parse(string text) => string.IsNullOrWhiteSpace(text) ? default : new(JsonDocument.Parse(text).RootElement);
    public static J Parse(byte[] text) => text.Length == 0 ? default : new(JsonDocument.Parse(text).RootElement);
    /// <summary>A file of the app itself (res://) or of its data (user://). Empty when there is none.</summary>
    public static J File(string path) => FileAccess.FileExists(path) ? Parse(FileAccess.GetFileAsBytes(path)) : default;
    /// <summary>The same value as if the server had sent it: from tuples, lists, strings and numbers. See <see cref="Text"/>.</summary>
    public static J Of(object? value) => Parse(Text(value));

    public bool None => !_set;
    public bool Has(string name) => !this[name].None;
    public bool IsObject => _set && _e.ValueKind == JsonValueKind.Object;
    public bool IsList => _set && _e.ValueKind == JsonValueKind.Array;
    public bool IsText => _set && _e.ValueKind == JsonValueKind.String;
    public bool IsNumber => _set && _e.ValueKind == JsonValueKind.Number;

    public J this[string name] => IsObject && _e.TryGetProperty(name, out var v) ? new(v) : default;
    public J this[int i] => IsList && i >= 0 && i < _e.GetArrayLength() ? new(_e[i]) : default;
    public int Count => IsList ? _e.GetArrayLength() : IsObject ? _e.EnumerateObject().Count() : 0;

    public string Str => !_set ? "" : _e.ValueKind == JsonValueKind.String ? _e.GetString()! : _e.GetRawText();
    public string Or(string other) => _set ? Str : other;
    public double Num => IsNumber ? _e.GetDouble() : IsText && double.TryParse(Str, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
    public float F => (float)Num;
    public float FOr(float other) => _set ? F : other;
    public int Int => IsNumber && _e.TryGetInt32(out var v) ? v : (int)Num;
    public int IntOr(int other) => _set ? Int : other;
    public long Long => IsNumber && _e.TryGetInt64(out var v) ? v : (long)Num;
    public bool Bool => _set && _e.ValueKind switch { JsonValueKind.True => true, JsonValueKind.Number => Num != 0, _ => false };
    public DateTimeOffset? Time => IsText && DateTimeOffset.TryParse(Str, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t : null;
    public string Raw => _set ? _e.GetRawText() : "null";

    public IEnumerable<string> Names => IsObject ? _e.EnumerateObject().Select(p => p.Name) : [];
    public IEnumerable<(string Name, J Value)> Pairs => IsObject ? _e.EnumerateObject().Select(p => (p.Name, new J(p.Value))) : [];
    public IEnumerator<J> GetEnumerator() { if (IsList) foreach (var v in _e.EnumerateArray()) yield return new(v); }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public List<string> Strings => this.Select(v => v.Str).ToList();
    public float[] Floats => this.Select(v => v.F).ToArray();
    public override string ToString() => Str;

    /// <summary>JSON from plain values. An object is a list of (string, object?) tuples: J.Text(new Body { ["login"] = name }) or Body.</summary>
    public static string Text(object? value)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream)) Write(w, value);
        return System.Text.Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    static void Write(Utf8JsonWriter w, object? value)
    {
        switch (value)
        {
            case null: w.WriteNullValue(); break;
            case string s: w.WriteStringValue(s); break;
            case bool b: w.WriteBooleanValue(b); break;
            case int i: w.WriteNumberValue(i); break;
            case long l: w.WriteNumberValue(l); break;
            case float f: w.WriteNumberValue(f); break;
            case double d: w.WriteNumberValue(d); break;
            case J j: if (j.None) w.WriteNullValue(); else j._e.WriteTo(w); break;
            case IDictionary map:
                w.WriteStartObject();
                foreach (DictionaryEntry e in map) { w.WritePropertyName((string)e.Key); Write(w, e.Value); }
                w.WriteEndObject();
                break;
            case IEnumerable list:
                w.WriteStartArray();
                foreach (var e in list) Write(w, e);
                w.WriteEndArray();
                break;
            default: w.WriteStringValue(Convert.ToString(value, CultureInfo.InvariantCulture)); break;
        }
    }
}

/// <summary>A JSON object to send: new Body { ["login"] = name, ["app"] = true }.</summary>
public sealed class Body : Dictionary<string, object?>;
