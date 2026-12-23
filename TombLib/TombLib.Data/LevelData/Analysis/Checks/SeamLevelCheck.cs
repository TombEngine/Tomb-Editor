#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Seams;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks the room geometry for T-junctions with <see cref="SeamCheck"/>: a corner of a face that lies inside a vertical edge of another face, within a room and across its portals.
/// Each finding is a warning on the sector of the face whose edge is split, since that face needs the fix.
/// </summary>
/// <remarks>
/// The level plays with a T-junction, but with vertex lighting the light jumps along the split edge and the edge can show a crack. Seams can be part of the design, so the check
/// reports and suggests and never changes the geometry.
/// </remarks>
public sealed class SeamLevelCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "seams";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Seams and cracks: T-junctions of the room geometry that the compiler writes, where a corner of a face lies inside a vertical edge of another face instead of on one of its "
            + "corners, within a room or across a portal. With vertex lighting the light jumps along that edge, and the edge can show a crack.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
        => SeamCheck.Check(level).Select(static finding => new LevelFinding(CheckId, LevelFindingSeverity.Warning, finding.Room, finding.Sector, finding.Message, finding.SuggestedFix));
}
