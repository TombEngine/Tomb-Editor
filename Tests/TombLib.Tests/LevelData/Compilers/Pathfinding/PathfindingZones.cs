using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.LevelOptions;

namespace TombLib.Tests.LevelData.Compilers.Pathfinding;

/// <summary>
/// The zones that the generator of the compilers builds for the small enemies (<see cref="ClassicZone.Basic"/> and <see cref="TombEngineZone.Basic"/>) of a level: an enemy walks from one sector
/// to another when both are in boxes of the same zone.
/// </summary>
internal sealed class PathfindingZones
{
    // The small enemies have the same number in both lists of zones.
    private const int BasicZone = (int)ClassicZone.Basic;

    private readonly PathfindingData _data;

    /// <summary>Generates the boxes, overlaps and zones of a level, from its rooms in the order that the compiler of its engine numbers them.</summary>
    /// <param name="level">The level.</param>
    public PathfindingZones(Level level)
    {
        IReadOnlyList<Room?> rooms = level.Settings.Engine.Options.IsUsed(LevelOption.RearrangeVerticalRooms) ? level.GetRearrangedRooms() : level.Rooms;

        _data = PathfindingGenerator.Generate(rooms, PathfindingRules.ForGame(level.Settings.GameVersion), new CollectingProgressReporter());
    }

    /// <summary>Tells whether a small enemy walks from one sector to another.</summary>
    /// <param name="flipped">Whether the flip maps are on, so a base room with a flip room is read as its flip room.</param>
    /// <param name="from">The room of the first sector.</param>
    /// <param name="start">The first sector.</param>
    /// <param name="to">The room of the second sector.</param>
    /// <param name="end">The second sector.</param>
    public bool Join(bool flipped, Room from, VectorInt2 start, Room to, VectorInt2 end)
        => ZoneAt(flipped, from, start) == ZoneAt(flipped, to, end);

    private int ZoneAt(bool flipped, Room room, VectorInt2 sector)
    {
        Room present = flipped ? room.AlternateRoom ?? room : room;
        int box = _data.SectorBox(present, sector.X, sector.Y);

        Assert.AreNotEqual(PathfindingData.NoBox, box, $"The sector {sector} of {present.Name} is in a box.");
        Assert.IsTrue(flipped ? _data.Boxes[box].Flipped : _data.Boxes[box].Unflipped, $"The box of the sector {sector} of {present.Name} is there in that state of the flip map.");

        return _data.Zone(BasicZone, flipped, box);
    }

}
