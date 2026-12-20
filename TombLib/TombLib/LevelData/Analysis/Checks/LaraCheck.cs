#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks the start of the level: exactly one Lara (moveable 0) is placed, and a loaded wad has her, so the compiler writes her into the level.
/// </summary>
/// <remarks>
/// Both compilers include a moveable only when a loaded wad has it, and keep one Lara and drop every other one to prevent a crash of the engine
/// (<c>LevelCompilerClassicTR.PrepareItems</c> and the same step of <c>LevelCompilerTombEngine</c>).
/// </remarks>
public sealed class LaraCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "lara";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Lara: the level has exactly one Lara (moveable 0) placed, and a loaded wad has her, so the compiler writes her into the level and the game has a start.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        MoveableInstance[] laras = [.. level.ExistingRooms.SelectMany(static room => room.Objects).OfType<MoveableInstance>().Where(static moveable => moveable.WadObjectId == WadMoveableId.Lara)];

        if (laras.Length == 0)
        {
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Error, null, null,
                "No Lara is placed in the level, so the game has no start.",
                "Place Lara (moveable 0) where the level starts.");

            yield break;
        }

        if (level.Settings.WadTryGetMoveable(WadMoveableId.Lara) is null)
        {
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Error, laras[0].Room, laras[0].SectorPosition,
                "Lara is placed, but no loaded wad has her (moveable 0), so the compiler leaves her out and the game has no Lara.",
                "Load a wad that has Lara.");
        }

        if (laras.Length == 1)
            yield break;

        foreach (MoveableInstance lara in laras)
        {
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, lara.Room, lara.SectorPosition,
                $"One of {laras.Length} Laras placed in the level. The compiler keeps one of them and removes the others, so which one the game starts with is not up to the builder.",
                "Delete every Lara but the one where the level starts.");
        }
    }
}
