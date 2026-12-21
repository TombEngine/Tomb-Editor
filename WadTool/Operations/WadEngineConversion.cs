#nullable enable

using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace WadTool.Operations;

/// <summary>Converts a wad of an older game to a wad of the newer engine: the objects that have a slot there, converted with the reference wad.</summary>
internal static class WadEngineConversion
{
    /// <summary>Makes a wad of the newer engine from a wad of an older game; the wad that is converted does not change.</summary>
    /// <param name="src">The wad to convert.</param>
    /// <param name="referenceWadPath">The reference wad of the newer engine, whose character object replaces the one of the older game.</param>
    /// <returns>The new wad, which has no file.</returns>
    public static Wad2 ToTombEngine(Wad2 src, string referenceWadPath)
    {
        Wad2 dest = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        Wad2 referenceWad = Wad2Loader.LoadFromFile(referenceWadPath, true);

        foreach (var moveable in src.Moveables)
        {
            var compatibleSlots = TrCatalog.GetMoveableTombEngineSlots(src.GameVersion, moveable.Key.TypeId);
            if (compatibleSlots.Count == 0)
                continue;

            var newId = new WadMoveableId(compatibleSlots[0]);

            WadMoveable mov;
            if (newId.TypeId == 0) // Copy Lara object directly from reference wad.
            {
                mov = referenceWad.Moveables[new WadMoveableId(0)].Clone();
            }
            else
            {
                mov = moveable.Value.Clone();
                mov.ConvertMoveable(src.GameVersion, referenceWad);
            }

            dest.Add(newId, mov);
        }

        foreach (var sequence in src.SpriteSequences)
        {
            uint? compatibleSlot = TrCatalog.GetSpriteSequenceTombEngineSlot(src.GameVersion, sequence.Key.TypeId);
            if (!compatibleSlot.HasValue)
                continue;

            var newId = new WadSpriteSequenceId(compatibleSlot.Value);

            dest.Add(newId, sequence.Value);
        }

        foreach (var staticObject in src.Statics)
            dest.Add(staticObject.Key, staticObject.Value);

        return dest;
    }
}
