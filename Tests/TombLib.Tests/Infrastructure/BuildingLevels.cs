using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.Tests.Infrastructure;

/// <summary>
/// Small levels for the tests of the building blocks, and the spatial analysis that judges what a block built: a block is planned on a level, written into it,
/// and then walked with the route finder, so a test checks what Lara can do and not the numbers of the plan.
/// </summary>
internal static class BuildingLevels
{
    /// <summary>The row of the interior of a hall.</summary>
    public const int Row = 2;

    /// <summary>
    /// Builds a hall along X: fourteen sectors with the border walls by five, so its open sectors are 1 to 12 on X and 1 to 3 on Z, with the floor at 0.
    /// </summary>
    /// <param name="game">The game version of the level.</param>
    /// <param name="ceiling">The height of the ceiling, in world units.</param>
    /// <returns>The builder of the level and the hall.</returns>
    public static (LevelBuilder Builder, RoomBuilder Hall) Hall(TRVersion.Game game = TRVersion.Game.TR4, int ceiling = Room.DefaultHeight)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder hall = builder.AddRoom("Hall", 14, 5, ceiling: ceiling);

        return (builder, hall);
    }

    /// <summary>Gets the movement rules over a level as it is now, with its movement profile for its game.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The rules.</returns>
    public static MovementRules RulesOf(Level level)
        => new(new LevelSpace(level), level.Settings.MovementProfile.ForGame(level.Settings.GameVersion));

    /// <summary>Finds the route of Lara between two sectors over a level as it is now.</summary>
    /// <param name="level">The level.</param>
    /// <param name="from">The start.</param>
    /// <param name="to">The goal.</param>
    /// <returns>The route.</returns>
    public static RouteResult Route(Level level, RoomCell from, RoomCell to)
        => new RouteFinder(RulesOf(level)).Find(from, to);
}
