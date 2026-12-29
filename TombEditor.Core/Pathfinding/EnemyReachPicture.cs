using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;

namespace TombEditor.Pathfinding;

/// <summary>What the 3D view shows of where the last selected enemy of a level can get to. A picture never changes; the service puts a new one in its place.</summary>
public sealed record EnemyReachPicture
{
    /// <summary>Gets the picture while the switch is off.</summary>
    public static EnemyReachPicture Off { get; } = new();

    /// <summary>Gets what it shows.</summary>
    public EnemyReachState State { get; init; }

    /// <summary>Gets the enemy, or <see langword="null"/> while there is none.</summary>
    public MoveableInstance? Enemy { get; init; }

    /// <summary>Gets how the enemy moves, or <see langword="null"/> while there is none or its movement is not known.</summary>
    public EnemyMovement? Movement { get; init; }

    /// <summary>Gets the game version of the level when the picture was made.</summary>
    public TRVersion.Game GameVersion { get; init; }

    /// <summary>Gets a value indicating whether it shows the level with the flip maps on.</summary>
    public bool IsFlipped { get; init; }

    /// <summary>Gets a value indicating whether the level or the enemy has changed since, so a new picture is on its way.</summary>
    public bool IsOutdated { get; init; }

    /// <summary>Gets a value indicating whether the level has more links between boxes than its engine allows. Some are missing then, as in the game.</summary>
    public bool MissesLinks { get; init; }

    /// <summary>Gets the floor that the enemy can get to; it is empty in every state but <see cref="EnemyReachState.Shown"/>.</summary>
    public EnemyReachFloor Floor { get; init; } = EnemyReachFloor.Empty;

    /// <summary>Gets the boxes that <see cref="Floor"/> was made from.</summary>
    internal PathfindingPreview? Preview { get; init; }

    /// <summary>Gets which of the boxes the enemy gets to.</summary>
    internal EnemyReachArea? Area { get; init; }

    /// <summary>Tells whether the enemy can get to sectors of a room. A doorway in the border of the room counts as the sector behind it.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sectors">The sectors.</param>
    /// <returns>How many of them it can get to; all numbers are zero while no floor is shown.</returns>
    public EnemyReachCount Count(Room room, IEnumerable<VectorInt2> sectors)
    {
        if (State != EnemyReachState.Shown || Preview is null || Area is null)
            return default;

        Room shown = PathfindingPreview.RoomIn(room, IsFlipped);
        var count = new EnemyReachCount();

        foreach (VectorInt2 sector in sectors.Distinct())
        {
            SectorPlace place = new SectorPlace(shown, sector).BehindWallPortal(IsFlipped);
            int box = Preview.BoxAt(place.Room, place.Sector.X, place.Sector.Y);
            bool exists = box != PathfindingData.NoBox && Preview.Exists(box, IsFlipped);
            EnemyBoxAccess access = exists ? Area.Boxes[box] : EnemyBoxAccess.None;

            count = new EnemyReachCount(
                count.Sectors + 1,
                count.WithoutBox + (exists ? 0 : 1),
                count.Reached + (access != EnemyBoxAccess.None ? 1 : 0),
                count.OnlyThroughBoxSectors + (access == EnemyBoxAccess.ThroughBlockable ? 1 : 0));
        }

        return count;
    }
}

/// <summary>How many of some sectors an enemy can get to.</summary>
/// <param name="Sectors">The number of sectors that were asked about.</param>
/// <param name="WithoutBox">Those where no enemy can walk.</param>
/// <param name="Reached">Those that the enemy can get to.</param>
/// <param name="OnlyThroughBoxSectors">Those of the reached ones that have the Box flag, or that it only gets to over sectors with the Box flag.</param>
public readonly record struct EnemyReachCount(int Sectors, int WithoutBox, int Reached, int OnlyThroughBoxSectors);
