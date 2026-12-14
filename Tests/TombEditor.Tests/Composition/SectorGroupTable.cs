using Nickelony.Toolkit.Commands;
using TombEditor.Commands;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The table that pins the cores of the Geometry and Sectors groups on purpose: every core is an Action (an agent may run it), and each has a title and a description in the English file.
/// </summary>
internal static class SectorGroupTable
{
    /// <summary>Gets the rows of the table.</summary>
    public static IReadOnlyList<GroupCommandRow> Rows { get; } =
    [
        new(SectorCommandIds.Raise, CommandKind.Action, "GeometryRaise"),
        new(SectorCommandIds.Randomize, CommandKind.Action, "GeometryRandomize"),
        new(SectorCommandIds.Realign, CommandKind.Action, "GeometryRealign"),
        new(SectorCommandIds.ConvertToQuads, CommandKind.Action, "GeometryConvertToQuads"),
        new(SectorCommandIds.Smooth, CommandKind.Action, "GeometrySmooth"),
        new(SectorCommandIds.Average, CommandKind.Action, "GeometryAverage"),
        new(SectorCommandIds.FlipSplit, CommandKind.Action, "GeometryFlipSplit"),
        new(SectorCommandIds.GridWalls, CommandKind.Action, "GeometryGridWalls"),
        new(SectorCommandIds.Flatten, CommandKind.Action, "GeometryFlatten"),
        new(SectorCommandIds.Reset, CommandKind.Action, "GeometryReset"),
        new(SectorCommandIds.AddPortal, CommandKind.Action, "GeometryAddPortal"),
        new(SectorCommandIds.SetKind, CommandKind.Action, "SectorsSetKind"),
        new(SectorCommandIds.SetFlag, CommandKind.Action, "SectorsSetFlag"),
        new(SectorCommandIds.SetDiagonal, CommandKind.Action, "SectorsSetDiagonal"),
        new(SectorCommandIds.ToggleForceFloorSolid, CommandKind.Action, "SectorsToggleForceFloorSolid")
    ];
}
