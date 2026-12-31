using System.Numerics;
using TombEditor.Extensions;
using TombEditor.TriggerLinks;

namespace TombEditor.Tests.TriggerLinks;

/// <summary>The border round the sectors of a trigger.</summary>
[TestClass]
public sealed class AreaOutlineTests
{
    [TestMethod]
    public void OnFlatGroundEachSideIsOneLine()
    {
        IReadOnlyList<(Vector3 From, Vector3 To)> lines = AreaOutline.Create(CreateRoom(8, 8, static (_, _) => new CornerHeights(256)), new SectorArea(2, 3, 3, 2));

        CollectionAssert.AreEquivalent(
            new[] { (At(2, 268, 3), At(5, 268, 3)), (At(5, 268, 3), At(5, 268, 5)), (At(2, 268, 5), At(5, 268, 5)), (At(2, 268, 3), At(2, 268, 5)) }, lines.ToArray());
    }

    [TestMethod]
    public void AStepHasAnUprightLine_AndASlopeALineOfItsOwn()
    {
        // The second sector is a step higher, and the third one goes up to the east.
        IReadOnlyList<(Vector3 From, Vector3 To)> lines = AreaOutline.Create(
            CreateRoom(4, 1, static (x, _) => x switch { 0 => new CornerHeights(0), 1 => new CornerHeights(256), _ => new CornerHeights(256, 512, 512, 256) }), new SectorArea(0, 0, 3, 1));

        (Vector3 From, Vector3 To)[] near = [.. lines.Where(static line => line.From.Z == 0.0f && line.To.Z == 0.0f)];

        CollectionAssert.AreEqual(new[] { (At(0, 12, 0), At(1, 12, 0)), (At(1, 12, 0), At(1, 268, 0)), (At(1, 268, 0), At(2, 268, 0)), (At(2, 268, 0), At(3, 524, 0)) }, near);
    }

    [TestMethod]
    public void SectorsOutOfTheRoomAreLeftOut()
    {
        RoomSectors room = CreateRoom(4, 4, static (_, _) => new CornerHeights(0));

        Assert.AreEqual(4, AreaOutline.Create(room, new SectorArea(3, 3, 5, 5)).Count);
        Assert.AreEqual(0, AreaOutline.Create(room, new SectorArea(4, 0, 2, 2)).Count);
        Assert.AreEqual(0, AreaOutline.Create(room, new SectorArea(1, 1, 0, 1)).Count);
    }

    private static Vector3 At(int x, int height, int z)
        => new(x * 1024.0f, height, z * 1024.0f);

    private static RoomSectors CreateRoom(int width, int length, Func<int, int, CornerHeights> getFloor) => new()
    {
        Room = new RoomId(1),
        Width = width,
        Length = length,
        Sectors = [.. Enumerable.Range(0, width).SelectMany(x => Enumerable.Range(0, length).Select(z => new LevelSector
        {
            X = x,
            Z = z,
            Kind = LevelSectorKind.Floor,
            Floor = new LevelSurface { Heights = getFloor(x, z) },
            Ceiling = new LevelSurface { Heights = new CornerHeights(4096) }
        }))]
    };
}
