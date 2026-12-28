using System.IO;
using System.Numerics;
using System.Threading;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Rooms;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Utils;

namespace TombEditor.Tests.Composition;

/// <summary>
/// Walls around a portal that the commands of the editor shaped with extra splits: a saved level draws them after loading with the faces and the textures that they had.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SavedPortalSplitsTests
{
    private const int Click = Level.FullClickHeight;

    // The wall of the first room with the portal, and the sector of it that is looked at.
    private const int Wall = 5;
    private const int Row = 2;

    // The floor of a pit rises, and the pit is back when the rooms flip. The split of the wall around it is seen in the flip room only.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ASplitThatOnlyTheFlipRoomShowsComesBack(bool isFloor)
        => WithTwoRooms("A split that only the flip room shows", (workspace, room, other) =>
        {
            SectorServices sectors = workspace.Get<SectorServices>();
            sectors.AddPortal(room, new RectangleInt2(Wall, 1, Wall, 4), other);

            Raise(sectors, other, Inside, 4, isFloor);
            Raise(sectors, other, new RectangleInt2(1, Row, 1, Row), 2, isFloor, isSplit: true);
            workspace.Get<FlipRooms>().Make(room, 1);
            Raise(sectors, room, Inside, 4, isFloor);

            SectorFace split = isFloor ? SectorFace.Wall_NegativeX_Floor2 : SectorFace.Wall_NegativeX_Ceiling2;
            Assert.IsFalse(room.IsFaceDefined(Wall, Row, split));
            Assert.IsTrue(room.AlternateRoom!.IsFaceDefined(Wall, Row, split), "The wall of the pit is cut by the split.");

            AssertTheWallsComeBack(workspace.Level);
        });

    // The wall had a split before it got its portal. A split of the room behind covers it, and is itself hidden since the floor in front of it rose.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ASplitOfThePortalWallThatIsCoveredStaysCovered(bool isFloor)
        => WithTwoRooms("A split of a portal wall that is covered", (workspace, room, other) =>
        {
            SectorServices sectors = workspace.Get<SectorServices>();
            Raise(sectors, room, new RectangleInt2(Wall, Row, Wall, Row), 6, isFloor);
            Raise(sectors, room, new RectangleInt2(Wall, Row, Wall, Row), 3, isFloor, isSplit: true);
            sectors.AddPortal(room, new RectangleInt2(Wall, 1, Wall, 4), other);

            Raise(sectors, other, Inside, 4, isFloor);
            Raise(sectors, other, new RectangleInt2(1, Row, 1, Row), 1, isFloor, isSplit: true);
            Raise(sectors, room, Inside, 2, isFloor);

            Sector wall = room.Sectors[Wall, Row];
            Assert.AreEqual(1, (isFloor ? wall.ExtraFloorSplits : wall.ExtraCeilingSplits).Count, "The wall kept its own split.");
            Assert.IsTrue(room.IsFaceDefined(Wall, Row, isFloor ? SectorFace.Wall_NegativeX_QA : SectorFace.Wall_NegativeX_WS));
            Assert.IsFalse(room.IsFaceDefined(Wall, Row, isFloor ? SectorFace.Wall_NegativeX_Floor2 : SectorFace.Wall_NegativeX_Ceiling2), "Nothing is seen of it.");

            AssertTheWallsComeBack(workspace.Level);
        });

    private static RectangleInt2 Inside => new(1, 1, 4, 4);

    // Up from the floor, or down from the ceiling.
    private static void Raise(SectorServices sectors, Room room, RectangleInt2 area, int clicks, bool isFloor, bool isSplit = false)
    {
        SectorVerticalPart part = (isFloor, isSplit) switch
        {
            (true, false) => SectorVerticalPart.QA,
            (true, true) => SectorVerticalPart.Floor2,
            (false, false) => SectorVerticalPart.WS,
            (false, true) => SectorVerticalPart.Ceiling2
        };

        sectors.Raise(room, new SectorRegion(area), (isFloor ? clicks : -clicks) * Click, part, smooth: false, oppositeDiagonal: false, ArrowType.EntireFace);
    }

    // Two rooms side by side on X: the wall sectors at the high X of the first lie over the floor sectors at X 1 of the second.
    private static void WithTwoRooms(string name, Action<Workspace, Room, Room> test)
    {
        StaWorker.Run(
            name,
            () =>
            {
                using var guard = new WindowCreationGuard();
                (Workspace workspace, FixtureHandles _) = FixtureWorkspace.Create(FixtureKind.TombEngine);
                test(workspace, AddRoom(workspace.Level, 60), AddRoom(workspace.Level, 64));

                return true;
            });

        static Room AddRoom(Level level, int x)
        {
            var room = new Room(level, 6, 6, Vector3.One, $"Room {x}") { Position = new VectorInt3(x, 0, 60) };
            level.AssignRoomToFree(room);
            room.BuildGeometry();

            return room;
        }
    }

    // Gives every face a texture of its own, saves, loads and compares the faces of every room.
    private static void AssertTheWallsComeBack(Level level)
    {
        LevelTexture texture = level.Settings.Textures[0];

        foreach (Room room in level.ExistingRooms)
        {
            foreach (Sector sector in room.Sectors)
            {
                for (SectorFace face = 0; face < SectorFace.Count; face++)
                {
                    float top = 64.0f * (int)face;
                    sector.SetFaceTexture(face, new TextureArea { Texture = texture, TexCoord0 = new(0.0f, top + 64.0f), TexCoord1 = new(0.0f, top), TexCoord2 = new(64.0f, top), TexCoord3 = new(64.0f, top + 64.0f) });
                }
            }

            room.BuildGeometry();
        }

        using var stream = new MemoryStream();
        Prj2Writer.SaveToPrj2(stream, level);
        stream.Position = 0;
        Level loaded = Prj2Loader.LoadFromPrj2("portals.prj2", stream, null, CancellationToken.None, new Prj2Loader.Settings { IgnoreWads = true });

        for (int i = 0; i < level.Rooms.Length; i++)
        {
            if (level.Rooms[i] is { } room)
                CollectionAssert.AreEqual(Describe(room), Describe(loaded.Rooms[i]), room.Name);
        }
    }

    private static string[] Describe(Room room)
        => [.. room.RoomGeometry.VertexRangeLookup.Select(entry => $"{entry.Key.Position} {entry.Key.Face} at {string.Join(" ", Enumerable.Range(entry.Value.Start, entry.Value.Count).Select(i => room.RoomGeometry.VertexPositions[i]))} texture {room.RoomGeometry.TriangleTextureAreas[entry.Value.Start / 3].TexCoord1.Y}").Order(StringComparer.Ordinal)];
}
