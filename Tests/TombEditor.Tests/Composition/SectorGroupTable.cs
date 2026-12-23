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
        new(SectorCommandIds.Raise, CommandKind.Action, "Geometry.Raise"),
        new(SectorCommandIds.Randomize, CommandKind.Action, "Geometry.Randomize"),
        new(SectorCommandIds.Realign, CommandKind.Action, "Geometry.Realign"),
        new(SectorCommandIds.ConvertToQuads, CommandKind.Action, "Geometry.ConvertToQuads"),
        new(SectorCommandIds.Smooth, CommandKind.Action, "Geometry.Smooth"),
        new(SectorCommandIds.Average, CommandKind.Action, "Geometry.Average"),
        new(SectorCommandIds.FlipSplit, CommandKind.Action, "Geometry.FlipSplit"),
        new(SectorCommandIds.GridWalls, CommandKind.Action, "Geometry.GridWalls"),
        new(SectorCommandIds.Flatten, CommandKind.Action, "Geometry.Flatten"),
        new(SectorCommandIds.Reset, CommandKind.Action, "Geometry.Reset"),
        new(SectorCommandIds.AddPortal, CommandKind.Action, "Geometry.AddPortal"),
        new(SectorCommandIds.DetachHalves, CommandKind.Action, "Geometry.DetachHalves"),
        new(SectorCommandIds.JoinHalves, CommandKind.Action, "Geometry.JoinHalves"),
        new(SectorCommandIds.Get, CommandKind.Query, "Sectors.Get"),
        new(SectorCommandIds.SetKind, CommandKind.Action, "Sectors.SetKind"),
        new(SectorCommandIds.SetFlag, CommandKind.Action, "Sectors.SetFlag"),
        new(SectorCommandIds.SetDiagonal, CommandKind.Action, "Sectors.SetDiagonal"),
        new(SectorCommandIds.ToggleForceFloorSolid, CommandKind.Action, "Sectors.ToggleForceFloorSolid")
    ];
}
