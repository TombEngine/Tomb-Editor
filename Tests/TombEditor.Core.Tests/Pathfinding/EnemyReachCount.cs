using TombEditor.Pathfinding;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;

namespace TombEditor.Tests.Pathfinding;

/// <summary>How many of some sectors an enemy can get to.</summary>
/// <param name="Sectors">The number of sectors that were asked about.</param>
/// <param name="WithoutBox">Those where no enemy can walk.</param>
/// <param name="Reached">Those that the enemy can get to.</param>
/// <param name="OnlyThroughBoxSectors">Those of the reached ones that have the Box flag, or that it only gets to over sectors with the Box flag.</param>
internal readonly record struct EnemyReachCount(int Sectors, int WithoutBox, int Reached, int OnlyThroughBoxSectors);

/// <summary>Reads from a picture which sectors the enemy gets to.</summary>
internal static class EnemyReachPictureExtensions
{
    /// <summary>Tells whether the enemy can get to sectors of a room. A sector counts as the floor that is seen there: behind a doorway, or below an opening.</summary>
    /// <param name="picture">What the view shows.</param>
    /// <param name="room">The room.</param>
    /// <param name="sectors">The sectors.</param>
    /// <returns>How many of them it can get to; all numbers are zero while no floor is shown.</returns>
    public static EnemyReachCount Count(this EnemyReachPicture picture, Room room, IEnumerable<VectorInt2> sectors)
    {
        if (picture.State != EnemyReachState.Shown || picture.Preview is not { } preview || picture.Area is not { } area)
            return default;

        Room shown = PathfindingPreview.RoomIn(room, picture.IsFlipped);
        var count = new EnemyReachCount();

        foreach (VectorInt2 sector in sectors.Distinct())
        {
            int box = new SectorPlace(shown, sector).BoxOnFloor(preview, picture.IsFlipped);
            bool exists = box != PathfindingData.NoBox && preview.Exists(box, picture.IsFlipped);
            EnemyBoxAccess access = exists ? area.Boxes[box] : EnemyBoxAccess.None;

            count = new EnemyReachCount(
                count.Sectors + 1,
                count.WithoutBox + (exists ? 0 : 1),
                count.Reached + (access != EnemyBoxAccess.None ? 1 : 0),
                count.OnlyThroughBoxSectors + (access == EnemyBoxAccess.ThroughBlockable ? 1 : 0));
        }

        return count;
    }
}
