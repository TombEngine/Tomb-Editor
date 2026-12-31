#nullable enable

using System.Threading;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.IO;

/// <summary>Copies the wads of one TR4 project to wads of TombEngine, with the objects of a reference wad that TombEngine needs beside them.</summary>
/// <param name="sourceVersion">The engine of the project.</param>
/// <param name="referenceWad">The wad of TombEngine.</param>
/// <param name="slots">The slots of the project, which are the same in all its wads.</param>
/// <param name="progressReporter">Is told what happens to each object.</param>
/// <param name="cancelToken">Stops the conversion.</param>
internal sealed class TombEngineWadConversion(TRVersion.Game sourceVersion, Wad2 referenceWad, TombEngineSlotMap slots, IProgressReporter progressReporter, CancellationToken cancelToken)
{
    // One stopwatch is enough for all wads of a level.
    private bool _hasStopwatch;

    /// <summary>Copies one wad. The moveables of the old wad are changed by it.</summary>
    /// <param name="wad">The wad of the project.</param>
    /// <returns>The new wad, which has no file yet.</returns>
    public Wad2 Convert(Wad2 wad)
    {
        cancelToken.ThrowIfCancellationRequested();

        var newWad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };

        if (wad.HasDamagedData)
            progressReporter.ReportWarn("Parts of the wad '" + wad.FileName + "' are damaged and could not be read. They will be missing from the converted wad.");

        foreach (var (id, moveable) in wad.Moveables)
            AddMoveable(newWad, id, moveable);

        foreach (var (id, @static) in wad.Statics)
            newWad.Statics.Add(id, @static);

        foreach (var (id, sequence) in wad.SpriteSequences)
        {
            cancelToken.ThrowIfCancellationRequested();
            AddSprites(newWad, id, sequence);
        }

        newWad.Sounds = wad.Sounds;
        newWad.ExtensionParts = wad.ExtensionParts;

        return newWad;
    }

    private void AddMoveable(Wad2 newWad, WadMoveableId id, WadMoveable moveable)
    {
        string name = TrCatalog.GetMoveableName(TRVersion.Game.TR4, id.TypeId);
        uint newSlot = slots.AssignMoveable(id.TypeId, out bool isInCatalog);
        string newName = TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, newSlot);

        if (!isInCatalog)
            progressReporter.ReportWarn("    Slot " + name + " is not supported by TombEngine and it will be remapped to " + newName);

        progressReporter.ReportInfo(name + " -> [" + newSlot + "] " + newName);

        moveable.ConvertMoveable(sourceVersion, referenceWad, progressReporter);

        switch (newName)
        {
            // The old Lara cannot do what Lara does in TombEngine.
            case "LARA":
                AddFromReference(newWad, newSlot);
                return;

            // The menu shows a stopwatch beside these.
            case "PC_LOAD_INV_ITEM" or "PC_SAVE_INV_ITEM" when !_hasStopwatch:
                progressReporter.ReportInfo("    Adding STOPWATCH from reference Wad2");
                AddFromReference(newWad, TombEngineSlotMap.SlotOf("STOPWATCH_ITEM"));
                _hasStopwatch = true;
                break;

            case "MOTORBIKE":
                progressReporter.ReportInfo("    Adding motorbike animations for motorbike");
                AddFromReference(newWad, TombEngineSlotMap.SlotOf("MOTORBIKE_LARA_ANIMS"));
                break;

            case "JEEP":
                progressReporter.ReportInfo("    Adding jeep animations for jeep");
                AddFromReference(newWad, TombEngineSlotMap.SlotOf("JEEP_LARA_ANIMS"));
                break;
        }

        newWad.Add(new WadMoveableId(newSlot), moveable);
    }

    private void AddSprites(Wad2 newWad, WadSpriteSequenceId id, WadSpriteSequence sequence)
    {
        string name = TrCatalog.GetMoveableName(TRVersion.Game.TR4, id.TypeId);
        uint newSlot = slots.AssignSprites(id.TypeId);
        string newName = TrCatalog.GetSpriteSequenceName(TRVersion.Game.TombEngine, newSlot);

        progressReporter.ReportInfo(name + ": -> [" + newSlot + "] " + newName);

        if (newName != "DEFAULT_SPRITES")
        {
            newWad.Add(new WadSpriteSequenceId(newSlot), sequence);
            return;
        }

        // TombEngine has a sequence for each effect where TR4 has all of them in this one.
        progressReporter.ReportInfo("    DEFAULT_SPRITES found, adding new sprites slots from a reference Wad2");

        foreach (var (newId, newSequence) in referenceWad.SpriteSequences)
        {
            if (newWad.Contains(newId))
                continue;

            progressReporter.ReportInfo("    Adding " + TrCatalog.GetSpriteSequenceName(TRVersion.Game.TombEngine, newId.TypeId));
            newWad.Add(newId, newSequence);
        }
    }

    private void AddFromReference(Wad2 newWad, uint slot)
        => newWad.Add(new WadMoveableId(slot), referenceWad.Moveables[new WadMoveableId(slot)]);
}
