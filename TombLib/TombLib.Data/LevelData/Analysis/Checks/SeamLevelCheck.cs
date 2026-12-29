#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Seams;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks the room geometry for T-junctions with <see cref="SeamCheck"/>: a corner of a face that lies inside a vertical edge of another face, within a room and across its portals.
/// Each finding is an information on the sector of the face whose edge is split, since that face needs the fix.
/// </summary>
/// <remarks>
/// The level plays with a T-junction, but with vertex lighting the light jumps along the split edge and the edge can show a crack. Most of them are never seen, and a level can have hundreds. Seams can be part of the design, so the check
/// reports and suggests and never changes the geometry.
/// </remarks>
public sealed class SeamLevelCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "seams";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("Seams.Name", "Seams");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("Seams.Description",
        "Lists wall faces that are drawn in one piece where a face beside them has a corner. The light can jump along such an edge, and a thin crack can show. Many of them are never seen in the game.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
        => SeamCheck.Check(level).Select(static finding => new LevelFinding(CheckId, LevelFindingSeverity.Information, finding.Room, finding.Sector, finding.Message, finding.SuggestedFix));
}
