#nullable enable

namespace TombEditor.Commands.Spatial;

/// <summary>
/// The Queries of the Space group: what is at a world point, the room and the step heights at a sector, how two rooms connect, a route for Lara between
/// two sectors, a running jump and a line of sight. Each one reads the level when it runs, with every flip map off (space.sector, space.route and space.jump turn on those of the flip rooms they are given), and changes nothing; each answer
/// carries the fingerprint of its values.
/// </summary>
/// <remarks>
/// The movement limits are those of the level (<see cref="TombLib.LevelData.LevelSettings.MovementProfile"/>, the engine defaults unless the builder changed them), without
/// crawling where the level is judged without it (<see cref="TombLib.LevelData.MovementProfile.Of"/>). A slot that names
/// no room, a flip room of the other queries, or a sector that is a wall or outside its room throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>.
/// </remarks>
public interface ISpatialServices
{
    /// <summary>Finds what is at a world point.</summary>
    /// <param name="point">The point.</param>
    /// <returns>The room and sector that hold it, the floor and ceiling there, and the rooms over it.</returns>
    PointAnswer At(WorldPoint point);

    /// <summary>Reads the room and the moves of Lara at a sector.</summary>
    /// <param name="sector">The sector.</param>
    /// <returns>The headroom, the floor and ceiling, and the move across each side.</returns>
    SectorAnswer Sector(SectorAddress sector);

    /// <summary>Finds whether and through which portals two rooms connect.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The direct portals and the chain of rooms.</returns>
    ConnectionAnswer Connection(ConnectionArguments arguments);

    /// <summary>Finds a route for Lara between two sectors.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The route, or how close the search got.</returns>
    RouteAnswer Route(RouteArguments arguments);

    /// <summary>Judges a running jump from one sector to another.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>Whether Lara lands, needs a grab or cannot reach it, and by what margin.</returns>
    JumpAnswer Jump(JumpArguments arguments);

    /// <summary>Checks the line of sight between two world points.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>Whether the line is clear, or where it is blocked.</returns>
    SightAnswer LineOfSight(SightArguments arguments);
}
