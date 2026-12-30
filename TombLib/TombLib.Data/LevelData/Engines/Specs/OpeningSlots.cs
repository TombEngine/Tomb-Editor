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

    // The control routines are RollingBallControl of tomb3 (traps.cpp), ClassicRollingBallControl of Tomb Engine (tr5_rollingball.cpp) and M_TestStop of TRX (rolling_ball.c), which also has the
    // numbers of Tomb Raider II.
    private static readonly IReadOnlyDictionary<uint, Boulder> s_bouldersOfTr2 = new Dictionary<uint, Boulder> { [60] = InTrx(384.0f), [83] = InTrx(1024.0f), [101] = InTrx(1024.0f) };

    private static readonly IReadOnlyDictionary<uint, Boulder> s_bouldersOfTr3 = new Dictionary<uint, Boulder>
    {
        [88] = new Boulder(320.0f, BoulderHeadroom.AboveItself, 832.0f),
        [89] = new Boulder(1088.0f, BoulderHeadroom.AboveItself, 2112.0f),
        [112] = new Boulder(1024.0f, BoulderHeadroom.AboveItself, 1024.0f),
        [126] = new Boulder(1024.0f, BoulderHeadroom.AboveItself, 1024.0f)
    };

    private static readonly IReadOnlyDictionary<uint, Boulder> s_bouldersOfTombEngine = new Dictionary<uint, Boulder>
    {
        [433] = new Boulder(320.0f, BoulderHeadroom.AboveItsFloor, 832.0f),
        [434] = new Boulder(1088.0f, BoulderHeadroom.AboveItsFloor, 2112.0f),
        [468] = new Boulder(320.0f, BoulderHeadroom.AboveItsFloor, 832.0f),
        [469] = new Boulder(null, BoulderHeadroom.AboveItsFloor)
    };

    // What has a floor function in the setup of each engine or alters the floor below it: floors that fall, blocks, trapdoors, bridges, and the lift of Tomb Raider II and III. For TR4 also the bridges
    // that newer wads have.
    private static readonly uint[] s_floorsOfTr1 = [35, .. Range(48, 52), 65, 66, .. Range(68, 70)];
    private static readonly uint[] s_floorsOfTr2 = [.. Range(55, 57), 65, .. Range(67, 70), 114, 115, .. Range(117, 119)];
    private static readonly uint[] s_floorsOfTr3 = [.. Range(83, 85), 95, .. Range(97, 100), 139, 140, .. Range(142, 144)];
    private static readonly uint[] s_floorsOfTr4 = [118, 119, 121, .. Range(122, 128), 150, .. Range(336, 338), .. Range(495, 497)];

    /// <summary>Gets the moveables of Tomb Raider: the doors, two trapdoors, the drawbridge and the boulder.</summary>
    public static OpeningMoveables OfTr1 { get; } = Create(opened: [.. Range(57, 64), 65, 66, 41], rolling: OfOneKind(new Boulder(512.0f), 38), floorObjects: s_floorsOfTr1);

    /// <summary>Gets the moveables of Tomb Raider in TRX, which also opens the big trapdoor.</summary>
    public static OpeningMoveables OfTr1X { get; } = Create(opened: [.. OfTr1.OpenStates.Keys, 67], rolling: OfOneKind(InTrx(512.0f), 38), floorObjects: [.. s_floorsOfTr1, 67]);

    /// <summary>Gets the moveables of Tomb Raider II: the doors, two trapdoors, the drawbridge, and the boulder, the multiple boulders and the storage drums.</summary>
    public static OpeningMoveables OfTr2 { get; } = Create(opened: [.. Range(106, 113), 114, 115, 63], rolling: s_bouldersOfTr2, floorObjects: s_floorsOfTr2);

    /// <summary>Gets the moveables of Tomb Raider II in TRX, which also opens the big trapdoor.</summary>
    public static OpeningMoveables OfTr2X { get; } = Create(opened: [.. OfTr2.OpenStates.Keys, 116], rolling: s_bouldersOfTr2, floorObjects: [.. s_floorsOfTr2, 116]);

    /// <summary>Gets the moveables of Tomb Raider III: the doors, two trapdoors, the drawbridge and everything that rolls like a boulder.</summary>
    public static OpeningMoveables OfTr3 { get; } = Create(opened: [.. Range(131, 138), 139, 140, 93], rolling: s_bouldersOfTr3, floorObjects: s_floorsOfTr3);

    /// <summary>Gets the moveables of Tomb Raider III in TRX, which also opens the big trapdoor.</summary>
    public static OpeningMoveables OfTr3X { get; } = Create(opened: [.. OfTr3.OpenStates.Keys, 141], rolling: new Dictionary<uint, Boulder> { [88] = InTrx(320.0f), [89] = InTrx(1088.0f), [112] = InTrx(1024.0f), [126] = InTrx(1024.0f) }, floorObjects: [.. s_floorsOfTr3, 141]);

    /// <summary>Gets the moveables of The Last Revelation: the doors, the double doors, the sequence door, the trapdoors and the rolling ball.</summary>
    public static OpeningMoveables OfTr4 { get; } = Create(opened: [.. Range(322, 329), 334, 340, .. Range(122, 128)], activated: [335], byHand: Range(330, 333), raised: Range(322, 329), floorBalls: Classic(130), floorObjects: s_floorsOfTr4);

    /// <summary>Gets the moveables of Chronicles: the doors, the double doors, the sequence door, the trapdoors and the rolling ball. Every second slot holds what an object needs for itself.</summary>
    public static OpeningMoveables OfTr5 { get; } = Create(
        opened: [.. Range(284, 310).Where(IsEven), 324, 328, .. Range(106, 112)],
        activated: [326],
        byHand: Range(316, 322).Where(IsEven),
        raised: Range(284, 310).Where(IsEven),
        floorBalls: Classic(114),
        floorObjects: [.. Range(103, 112), 133, .. Range(448, 453)]);

    /// <summary>Gets the moveables of Tomb Engine: the doors of all games, the trapdoors, the boulders of the first three games and the rolling ball of the later ones.</summary>
    public static OpeningMoveables OfTombEngine { get; } = Create(
        opened: [.. Range(850, 879), .. Range(890, 893), 898, .. Range(375, 381)],
        activated: Range(894, 897),
        byHand: Range(882, 889),
        raised: Range(850, 879),
        rolling: s_bouldersOfTombEngine,
        floorBalls: new FloorBalls(new HashSet<uint> { 383 }, 511.0f, FeelCeilings: true),
        floorObjects: [.. Range(372, 381), .. Range(388, 392), 423, .. Range(435, 444), .. Range(1340, 1345)]);

    private static OpeningMoveables Create(IEnumerable<uint> opened, IEnumerable<uint>? activated = null, IEnumerable<uint>? byHand = null, IEnumerable<uint>? raised = null, IReadOnlyDictionary<uint, Boulder>? rolling = null, FloorBalls? floorBalls = null, IEnumerable<uint>? floorObjects = null) => new()
    {
        OpenStates = opened.Select(static slot => KeyValuePair.Create<uint, IReadOnlyList<ushort>>(slot, [Open]))
            .Concat((byHand ?? []).Select(static slot => KeyValuePair.Create<uint, IReadOnlyList<ushort>>(slot, [Pushed, Pulled])))
            .ToFrozenDictionary(),

        OpenedByFirstAnimation = (activated ?? []).ToFrozenSet(),
        RaisedByOcb = (raised ?? []).ToFrozenSet(),
        Rolling = (rolling ?? new Dictionary<uint, Boulder>()).ToFrozenDictionary(),
        FloorBalls = floorBalls,
        FloorObjects = (floorObjects ?? []).ToFrozenSet()
    };

    // The ball of TR4 and TR5, which have the same routine.
    private static FloorBalls Classic(uint slot)
        => new(new HashSet<uint> { slot }, Level.HalfSectorSizeUnit, FeelCeilings: false);

    private static Boulder InTrx(float ahead)
        => new(ahead, BoulderHeadroom.AboveTheFloorAhead);

    private static Dictionary<uint, Boulder> OfOneKind(Boulder boulder, uint slot)
        => new() { [slot] = boulder };

    private static IEnumerable<uint> Range(uint first, uint last)
        => Enumerable.Range((int)first, (int)(last - first) + 1).Select(static slot => (uint)slot);

    private static bool IsEven(uint slot)
        => slot % 2 == 0;
}
