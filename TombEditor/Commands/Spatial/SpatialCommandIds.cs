#nullable enable

namespace TombEditor.Commands.Spatial;

/// <summary>
/// The ids of the Queries of the Space group: what is at a point, the room and the moves at a sector, how two rooms connect, a route for Lara, a jump and
/// a line of sight. Each one reads the level with every flip map off and changes nothing.
/// </summary>
public static class SpatialCommandIds
{
    /// <summary>Finds what is at a world point (<see cref="WorldPoint"/>, answering <see cref="PointAnswer"/>).</summary>
    public const string At = "space.at";

    /// <summary>Reads the room and the moves of Lara at a sector (<see cref="SectorAddress"/>, answering <see cref="SectorAnswer"/>).</summary>
    public const string Sector = "space.sector";

    /// <summary>Finds whether and through which portals two rooms connect (<see cref="ConnectionArguments"/>, answering <see cref="ConnectionAnswer"/>).</summary>
    public const string Connection = "space.connection";

    /// <summary>Finds a route for Lara between two sectors (<see cref="RouteArguments"/>, answering <see cref="RouteAnswer"/>).</summary>
    public const string Route = "space.route";

    /// <summary>Judges a running jump from one sector to another (<see cref="JumpArguments"/>, answering <see cref="JumpAnswer"/>).</summary>
    public const string Jump = "space.jump";

    /// <summary>Checks the line of sight between two world points (<see cref="SightArguments"/>, answering <see cref="SightAnswer"/>).</summary>
    public const string LineOfSight = "space.line-of-sight";
}
