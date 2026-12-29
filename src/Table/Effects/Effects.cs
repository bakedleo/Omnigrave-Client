using Godot;

namespace Omnigrave.Tables;
/// <summary>Something that happens at the table, for the eye. Kinds: see <see cref="Effects"/>.</summary>
public sealed record Fx(string Kind, string? Key = null, string? To = null, int Side = 0, int Amount = 0, string How = "", Color? Tint = null);
