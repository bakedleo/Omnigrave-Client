using Godot;

namespace Omnigrave.Tables;

/// <summary>
/// Something that happens at the table, for the eye. Kinds: "summon" (How: normal, special, flip, or extra for a monster out of the Extra
/// Deck), "set", "activate" (a card or effect goes on the chain, Amount: its number), "resolve", "negate", "destroy", "banish", "draw", "damage", "heal",
/// "pay" (Side, Amount), "attack", "finish" (the blow that ends the game, Side: who loses), "forge", "awaken", "turn", "phase", "win", "lose".
/// </summary>
public sealed record Fx(string Kind, string? Key = null, string? To = null, int Side = 0, int Amount = 0, string How = "", Color? Tint = null);

/// <summary>
/// What a duel looks like beyond moving cards: light, sparks, rings. All of it is short, never covers a card's name, text or numbers for longer
/// than a moment, and does less on Low. Nodes go into <see cref="Root"/>, whose axes are the arena's.
/// </summary>
public class Effects(TableView table)
{
    protected TableView Table => table;
    public Node3D Root { get { if (field is null) { field = new Node3D(); table.AddChild(field); } return field; } }

    /// <summary>One thing happens, with the cards it is about as they are on the new board (null when not on it).</summary>
    public virtual void Play(Fx fx, CardNode? card, CardNode? to) { }
    /// <summary>An attack touches its target (null: the other player), going `way`.</summary>
    public virtual void Impact(CardNode from, CardNode? to, Vector3 way) { }
    /// <summary>A card came to lie on the field or a pile.</summary>
    public virtual void Landed(CardNode card) { }
    public virtual void Tick(float delta) { }
    public virtual void Clear() { }
}
