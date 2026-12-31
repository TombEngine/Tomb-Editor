#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace WadTool.Operations;

/// <summary>Converts a wad of an older game to a wad of the newer engine: the objects that have a slot there, converted with the reference wad.</summary>
internal static class WadEngineConversion
{
    /// <summary>Finds the slot in the newer engine for every object of a wad of an older game.</summary>
    /// <param name="src">The wad to convert.</param>
    /// <returns>The objects in the order in which they are converted, each with its new slot or <see langword="null"/> when there is none. A later object replaces an earlier one in the same slot.</returns>
    public static IReadOnlyList<(IWadObjectId From, IWadObjectId? To)> Plan(Wad2 src)
        =>
        [
            .. src.Moveables.Keys.Select(id => ((IWadObjectId)id, (IWadObjectId?)FindSlot(src, id))),
            .. src.SpriteSequences.Keys.Select(id => ((IWadObjectId)id, (IWadObjectId?)FindSlot(src, id))),
            .. src.Statics.Keys.Select(static id => ((IWadObjectId)id, (IWadObjectId?)id))
        ];

    /// <summary>Finds the objects of a plan that a later one replaces, because both go to the same slot.</summary>
    /// <param name="plan">The plan of <see cref="Plan"/>.</param>
    public static IEnumerable<IWadObjectId> FindOverwritten(IReadOnlyList<(IWadObjectId From, IWadObjectId? To)> plan)
        => plan.Where(static item => item.To is not null).GroupBy(static item => item.To).SelectMany(static same => same.SkipLast(1)).Select(static item => item.From);

    /// <summary>Finds what a wad of the newer engine does not hold of the older one.</summary>
    /// <param name="src">The wad to convert.</param>
    /// <returns>What it would lose.</returns>
    public static WadConversionLosses FindLosses(Wad2 src)
    {
        var plan = Plan(src);

        return new WadConversionLosses(
            [.. plan.Where(static item => item.To is null).Select(static item => item.From)],
            [.. FindOverwritten(plan)],
            src.AnimatedTextureSets.Count,
            !string.IsNullOrEmpty(src.UserNotes));
    }

    /// <summary>Makes a wad of the newer engine from a wad of an older game; the wad that is converted does not change.</summary>
    /// <param name="src">The wad to convert.</param>
    /// <param name="referenceWadPath">The reference wad of the newer engine, whose character object replaces the one of the older game.</param>
    /// <returns>The new wad, which has no file.</returns>
    public static Wad2 ToTombEngine(Wad2 src, string referenceWadPath)
    {
        Wad2 dest = new Wad2 { GameVersion = TRVersion.Game.TombEngine, ExtensionParts = src.ExtensionParts };
        Wad2 referenceWad = Wad2Loader.LoadFromFile(referenceWadPath, true);

        foreach (var (from, to) in Plan(src))
        {
            if (to is not null)
                dest.Add(to, from is WadMoveableId id ? Convert(src, id, (WadMoveableId)to, referenceWad) : src.TryGet(from));
        }

        return dest;
    }

    private static WadMoveable Convert(Wad2 src, WadMoveableId from, WadMoveableId to, Wad2 referenceWad)
    {
        // Copy Lara object directly from reference wad.
        if (to.TypeId == 0)
            return referenceWad.Moveables[new WadMoveableId(0)].Clone();

        var moveable = src.Moveables[from].Clone();
        moveable.ConvertMoveable(src.GameVersion, referenceWad);

        return moveable;
    }

    private static WadMoveableId? FindSlot(Wad2 src, WadMoveableId id)
        => TrCatalog.GetMoveableTombEngineSlots(src.GameVersion, id.TypeId) is { Count: > 0 } slots ? new WadMoveableId(slots[0]) : null;

    private static WadSpriteSequenceId? FindSlot(Wad2 src, WadSpriteSequenceId id)
        => TrCatalog.GetSpriteSequenceTombEngineSlot(src.GameVersion, id.TypeId) is { } slot ? new WadSpriteSequenceId(slot) : null;
}
