#nullable enable

using System.Collections.Generic;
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
    private static readonly FindingFormat s_none = new("Lara.None", "No Lara is placed in the level, so the game has no start.");
    private static readonly FindingFormat s_placeHer = new("Lara.PlaceHer", "Place Lara (moveable 0) where the level starts. Only the title and the cutscene levels of Tomb Raider I to III need none.");
    private static readonly FindingFormat s_notInWad = new("Lara.NotInWad", "Lara is placed, but no loaded wad has her (moveable 0), so the compiler leaves her out and the game has no Lara.");
    private static readonly FindingFormat s_loadHer = new("Lara.LoadHer", "Load a wad that has Lara.");
    private static readonly FindingFormat s_several = new("Lara.Several", "This is one of {0} Laras in the level. The compiler keeps one of them and removes the others, so you cannot tell where the game starts.");
    private static readonly FindingFormat s_deleteOthers = new("Lara.DeleteOthers", "Delete every Lara but the one where the level starts.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "lara";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("Lara.Name", "Lara");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("Lara.Description",
        "Looks for the one Lara that a level needs: placed once, and in a loaded wad.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        MoveableInstance[] laras = [.. LaraStart.PlacedLaras(level)];

        if (laras.Length == 0)
        {
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Error, null, null, s_none, s_placeHer);

            yield break;
        }

        if (level.Settings.WadTryGetMoveable(WadMoveableId.Lara) is null)
        {
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Error, laras[0].Room, laras[0].SectorPosition, s_notInWad, s_loadHer) { Object = laras[0] };
        }

        if (laras.Length == 1)
            yield break;

        foreach (MoveableInstance lara in laras)
        {
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, lara.Room, lara.SectorPosition, s_several.With(laras.Length), s_deleteOthers) { Object = lara };
        }
    }
}
