#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>What the check knows of a door or a trapdoor while it plays the level: which code bits are set, and whether it is open.</summary>
/// <param name="door">The door or the trapdoor.</param>
/// <param name="role">What kind of door it is, or <see cref="PlayRole.None"/> for a trapdoor, which the report does not list.</param>
/// <param name="missing">Whether no loaded wad has it, so nothing stands in the doorway.</param>
internal sealed class PlayDoor(MoveableInstance door, PlayRole role, bool missing)
{
    /// <summary>All five code bits, with which the engines run an object.</summary>
    public const byte AllCodeBits = 0x1F;

    public MoveableInstance Door { get; } = door;

    public PlayRole Role { get; } = role;

    public bool Missing { get; } = missing;

    public bool StartsOpen { get; } = !missing && (door.CodeBits & AllCodeBits) == AllCodeBits;

    public byte Bits { get; set; } = (byte)(door.CodeBits & AllCodeBits);

    /// <summary>Gets or sets the step from which on Lara gets through it, or <see langword="null"/> while it is shut.</summary>
    public int? OpenedAt { get; set; }

    /// <summary>Gets or sets whether only a TRNG trigger opened it, of which the check does not know what it does.</summary>
    public bool IsAssumed { get; set; }

    /// <summary>Gets or sets whether a key trigger acted on it while it was shut whose item the level does not have.</summary>
    public bool NeedsMissingItem { get; set; }

    /// <summary>Gets or sets what names the door when no trigger opens it.</summary>
    public FindingText? ScriptedIn { get; set; }

    /// <summary>Gets the floors that a trapdoor or a drawbridge makes.</summary>
    public List<Deck> Decks { get; } = [];

    /// <summary>Opens it for a step.</summary>
    /// <param name="step">The step.</param>
    public void Open(int step)
    {
        OpenedAt = step;

        foreach (Deck deck in Decks)
            Apply(deck);
    }

    /// <summary>
    /// Adds a floor that it makes, as open or shut as it is. A trapdoor is a floor until it opens, and then a way through. It stays a floor as well: Lara can walk on it before she opens it. A drawbridge is a floor
    /// only when it is open, and never in the way.
    /// </summary>
    /// <param name="deck">The floor.</param>
    /// <param name="isDrawbridge">Whether it is a floor only when it is open.</param>
    public void Add(Deck deck, bool isDrawbridge)
    {
        deck.CanStand = !isDrawbridge;
        deck.CanPass = isDrawbridge;
        Decks.Add(deck);

        if (OpenedAt is not null)
            Apply(deck);
    }

    private static void Apply(Deck deck)
    {
        deck.CanStand = true;
        deck.CanPass = true;
    }
}
