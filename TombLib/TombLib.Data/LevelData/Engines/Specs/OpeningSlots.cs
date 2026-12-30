#nullable enable

using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>The moveables that open or roll in a way that is known, by engine, as the sources of the engines tell.</summary>
internal static class OpeningSlots
{
    // The state that every closed door and trapdoor is asked for, and the two states of a door that Lara opens by hand: away from her and towards her.
    private const ushort Open = 1;
    private const ushort Pushed = 2;
    private const ushort Pulled = 3;

    /// <summary>Gets the moveables of Tomb Raider: the doors, two trapdoors, the drawbridge and the boulder.</summary>
    public static OpeningMoveables OfTr1 { get; } = Create(opened: [.. Range(57, 64), 65, 66, 41], rolling: [38]);

    /// <summary>Gets the moveables of Tomb Raider in TRX, which also opens the big trapdoor.</summary>
    public static OpeningMoveables OfTr1X { get; } = Create(opened: [.. OfTr1.OpenStates.Keys, 67], rolling: OfTr1.Rolling);

    /// <summary>Gets the moveables of Tomb Raider II: the doors, two trapdoors, the drawbridge, and the boulder, the multiple boulders and the storage drums.</summary>
    public static OpeningMoveables OfTr2 { get; } = Create(opened: [.. Range(106, 113), 114, 115, 63], rolling: [60, 83, 101]);

    /// <summary>Gets the moveables of Tomb Raider II in TRX, which also opens the big trapdoor.</summary>
    public static OpeningMoveables OfTr2X { get; } = Create(opened: [.. OfTr2.OpenStates.Keys, 116], rolling: OfTr2.Rolling);

    /// <summary>Gets the moveables of Tomb Raider III: the doors, two trapdoors, the drawbridge and everything that rolls like a boulder.</summary>
    public static OpeningMoveables OfTr3 { get; } = Create(opened: [.. Range(131, 138), 139, 140, 93], rolling: [88, 89, 112, 126]);

    /// <summary>Gets the moveables of Tomb Raider III in TRX, which also opens the big trapdoor.</summary>
    public static OpeningMoveables OfTr3X { get; } = Create(opened: [.. OfTr3.OpenStates.Keys, 141], rolling: OfTr3.Rolling);

    /// <summary>Gets the moveables of The Last Revelation: the doors, the double doors, the sequence door, the trapdoors and the rolling ball.</summary>
    public static OpeningMoveables OfTr4 { get; } = Create(opened: [.. Range(322, 329), 334, 335, 340, .. Range(122, 128)], byHand: Range(330, 333), raised: Range(322, 329), floorBalls: Classic(130));

    /// <summary>Gets the moveables of Chronicles: the doors, the double doors, the sequence door, the trapdoors and the rolling ball. Every second slot holds what an object needs for itself.</summary>
    public static OpeningMoveables OfTr5 { get; } = Create(
        opened: [.. Range(284, 310).Where(IsEven), 324, 326, 328, .. Range(106, 112)],
        byHand: Range(316, 322).Where(IsEven),
        raised: Range(284, 310).Where(IsEven),
        floorBalls: Classic(114));

    /// <summary>Gets the moveables of Tomb Engine: the doors of all games, the trapdoors, the boulders of the first three games and the rolling ball of the later ones.</summary>
    public static OpeningMoveables OfTombEngine { get; } = Create(
        opened: [.. Range(850, 879), .. Range(890, 898), .. Range(375, 381)],
        byHand: Range(882, 889),
        raised: Range(850, 879),
        rolling: [433, 434, 468, 469],
        floorBalls: new FloorBalls(new HashSet<uint> { 383 }, 511.0f, FeelCeilings: true));

    private static OpeningMoveables Create(IEnumerable<uint> opened, IEnumerable<uint>? byHand = null, IEnumerable<uint>? raised = null, IEnumerable<uint>? rolling = null, FloorBalls? floorBalls = null) => new()
    {
        OpenStates = opened.Select(static slot => KeyValuePair.Create<uint, IReadOnlyList<ushort>>(slot, [Open]))
            .Concat((byHand ?? []).Select(static slot => KeyValuePair.Create<uint, IReadOnlyList<ushort>>(slot, [Pushed, Pulled])))
            .ToFrozenDictionary(),

        RaisedByOcb = (raised ?? []).ToFrozenSet(),
        Rolling = (rolling ?? []).ToFrozenSet(),
        FloorBalls = floorBalls
    };

    // The ball of TR4 and TR5, which have the same routine.
    private static FloorBalls Classic(uint slot)
        => new(new HashSet<uint> { slot }, Level.HalfSectorSizeUnit, FeelCeilings: false);

    private static IEnumerable<uint> Range(uint first, uint last)
        => Enumerable.Range((int)first, (int)(last - first) + 1).Select(static slot => (uint)slot);

    private static bool IsEven(uint slot)
        => slot % 2 == 0;
}
