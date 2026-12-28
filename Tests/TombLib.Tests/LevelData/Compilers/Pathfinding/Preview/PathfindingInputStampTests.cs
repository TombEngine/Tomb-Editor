using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// Which changes of a level give a new pathfinding preview: each kind of thing that the generator reads, one by one, and nothing that it does not read. A preview that stays after a change of an
/// input shows boxes that the level file does not get.
/// </summary>
[TestClass]
public class PathfindingInputStampTests
{
    private const int Click = Level.FullClickHeight;

    // A hall with a flip room, beside it a side room and under it a cellar with a flip room of the same flip map. The hall has a diagonal step at (2, 6), a fold at (4, 6) and a ghost block at (6, 6).
    private static readonly Dictionary<string, Action<Scene>> s_inputs = new(StringComparer.Ordinal)
    {
        ["the game version"] = scene => scene.Level.Settings.GameVersion = TRVersion.Game.TR5,
        ["the order of the rooms"] = scene => (scene.Level.Rooms[1], scene.Level.Rooms[2]) = (scene.Level.Rooms[2], scene.Level.Rooms[1]),
        ["a new room"] = scene => scene.Builder.AddRoom("Annex", 4, 4, new VectorInt3(30, 0, 0)),
        ["a room that is gone"] = scene => scene.Level.Rooms[Array.IndexOf(scene.Level.Rooms, scene.Apart.Room)] = null,
        ["another room of the same content"] = scene => scene.ReplaceApart(),
        ["the size of a room"] = scene => RoomArea.Resize(scene.Apart.Room, scene.Level, new RectangleInt2(0, 0, 4, 5), useFloor: true),
        ["the place of a room on X"] = scene => scene.Apart.Room.Position += new VectorInt3(1, 0, 0),
        ["the place of a room on Z"] = scene => scene.Apart.Room.Position += new VectorInt3(0, 0, 1),
        ["the height of a room"] = scene => scene.Apart.Room.Position += new VectorInt3(0, Click, 0),
        ["water in a room"] = scene => scene.Side.Room.Properties.Type = RoomType.Water,
        ["a room left out of pathfinding"] = scene => scene.Side.Room.Properties.FlagExcludeFromPathFinding = true,
        ["a flip room that is one no longer"] = scene => scene.Hall.Room.AlternateRoom = scene.HallFlipped.Room.AlternateBaseRoom = null,
        ["the flip map number"] = scene => scene.Hall.Room.AlternateGroup = scene.HallFlipped.Room.AlternateGroup = 2,

        ["a wall"] = scene => scene.Hall.Walls(One(1, 1)),
        ["a diagonal wall"] = scene => scene.Hall.DiagonalWall(1, 1, DiagonalSplit.XnZp),
        ["the box flag"] = scene => scene.Hall.Flags(One(1, 1), SectorFlags.Box),
        ["a monkey swing"] = scene => scene.Hall.Flags(One(1, 1), SectorFlags.Monkey),
        ["the not-walkable flag"] = scene => scene.Hall.Flags(One(1, 1), SectorFlags.NotWalkableFloor),
        ["a floor made solid over a portal"] = scene => scene.Hall.Room.Sectors[4, 2].ForceFloorSolid = true,

        ["the floor at XnZp"] = scene => scene.HallSector(1, 1).Floor.XnZp += Click,
        ["the floor at XpZp"] = scene => scene.HallSector(1, 1).Floor.XpZp += Click,
        ["the floor at XpZn"] = scene => scene.HallSector(1, 1).Floor.XpZn += Click,
        ["the floor at XnZn"] = scene => scene.HallSector(1, 1).Floor.XnZn += Click,
        ["the ceiling at XnZp"] = scene => scene.HallSector(1, 1).Ceiling.XnZp += Click,
        ["the ceiling at XpZp"] = scene => scene.HallSector(1, 1).Ceiling.XpZp += Click,
        ["the ceiling at XpZn"] = scene => scene.HallSector(1, 1).Ceiling.XpZn += Click,
        ["the ceiling at XnZn"] = scene => scene.HallSector(1, 1).Ceiling.XnZn += Click,
        ["the corner of a diagonal step"] = scene => scene.HallSector(2, 6).Floor.DiagonalSplit = DiagonalSplit.XpZn,
        ["the direction of a fold"] = scene => scene.HallSector(4, 6).Floor.SplitDirectionToggled = true,
        ["a step half of the floor with heights of its own"] = scene => scene.Hall.StepHalf(2, 6, floor: true, atLowXEnd: Click, atHighXEnd: 0),
        ["a step half of the ceiling with heights of its own"] = scene => scene.Hall.StepHalf(2, 6, floor: false, atLowXEnd: 9 * Click, atHighXEnd: 8 * Click),

        ["a new ghost block"] = scene => scene.Hall.GhostBlock(1, 1, default, default),
        ["a ghost block that is gone"] = scene => scene.Hall.Room.RemoveObject(scene.Level, scene.Ghost).ToList(),
        ["the floor of a ghost block"] = scene => scene.Ghost.Floor.XnZp += Click,
        ["the ceiling of a ghost block"] = scene => scene.Ghost.Ceiling.XpZn -= Click,
        ["the diagonal of a ghost block"] = scene => scene.Ghost.SetDiagonalStep(floor: true),
        ["a wall in one half of a ghost block"] = scene => scene.Ghost.SetShape(Cut, Cut, wallHalf: true),

        ["the opacity of a wall portal"] = scene => SetOpacity(scene.WallPortal, PortalOpacity.SolidFaces),
        ["the opacity of a floor portal"] = scene => SetOpacity(scene.FloorPortal, PortalOpacity.SolidFaces),
        ["a new portal"] = scene => scene.Hall.Portal(One(9, 6), PortalDirection.WallPositiveX, scene.Side.Room),
        ["a wall portal that is gone"] = scene => scene.Hall.Room.RemoveObject(scene.Level, scene.WallPortal).ToList(),
        ["a floor portal that is gone"] = scene => scene.Hall.Room.RemoveObject(scene.Level, scene.FloorPortal).ToList()
    };

    private static readonly Dictionary<string, Action<Scene>> s_others = new(StringComparer.Ordinal)
    {
        ["a texture"] = scene => scene.HallSector(1, 1).Looks.SetTexture(SectorFace.Floor, FaceTextures.Tile),
        ["a light"] = scene => scene.Hall.Add(new LightInstance(LightType.Point) { Position = new Vector3(1536.0f, 512.0f, 1536.0f) }),
        ["the ambient light"] = scene => scene.Hall.Room.Properties.AmbientLight = Vector3.One,
        ["an object"] = scene => scene.Hall.Add(new MoveableInstance { Position = new Vector3(1536.0f, 0.0f, 1536.0f) }),
        ["a trigger"] = scene => scene.Hall.Add(new TriggerInstance(One(1, 1))),
        ["the flags of a sector for death, climbing and triggers"] = scene => scene.Hall.Flags(One(1, 1), SectorFlags.DeathFire | SectorFlags.Beetle | SectorFlags.TriggerTriggerer | SectorFlags.ClimbAny),
        ["snow in a room"] = scene => scene.Side.Room.Properties.Type = RoomType.Snow,
        ["a portal with faces that can be walked through"] = scene => SetOpacity(scene.WallPortal, PortalOpacity.TraversableFaces),
        ["an extra split of a wall"] = scene => scene.Hall.FloorSplit(1, 1, new SectorSplit { XnZp = -Click, XpZp = -Click, XpZn = -Click, XnZn = -Click }),
        ["the name of a room"] = scene => scene.Hall.Room.Name = "Renamed",
        ["a hidden room"] = scene => scene.Hall.Room.Properties.Hidden = true,
        ["the drawn faces of a portal that stays open"] = scene => scene.WallPortal.Effect = PortalEffectType.ClassicMirror
    };

    public static IEnumerable<object[]> Inputs
        => s_inputs.Keys.Select(static name => new object[] { name });

    public static IEnumerable<object[]> Others
        => s_others.Keys.Select(static name => new object[] { name });

    private static SectorSurface Cut => new() { DiagonalSplit = DiagonalSplit.XnZp };

    [TestMethod]
    [DynamicData(nameof(Inputs), DynamicDataSourceType.Property)]
    public void AChangeOfAnInputGivesANewPreview(string name)
    {
        var scene = new Scene();
        PathfindingPreview before = PathfindingPreview.Build(scene.Level);
        Assert.AreSame(before, PathfindingSnapshot.Take(scene.Level).Build(before), "the level has not changed yet");

        s_inputs[name](scene);

        PathfindingPreview after = PathfindingSnapshot.Take(scene.Level).Build(before);
        Assert.AreNotSame(before, after);
        Assert.AreEqual(TextOf(DataOf(scene.Level)), TextOf(after.Data));
    }

    [TestMethod]
    [DynamicData(nameof(Others), DynamicDataSourceType.Property)]
    public void AChangeOfSomethingElseKeepsThePreview_WhichStaysRight(string name)
    {
        var scene = new Scene();
        PathfindingPreview before = PathfindingPreview.Build(scene.Level);

        s_others[name](scene);

        Assert.AreSame(before, PathfindingSnapshot.Take(scene.Level).Build(before));
        Assert.AreEqual(TextOf(DataOf(scene.Level)), TextOf(before.Data));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TheFlipMapNumberDecidesWhetherAFloorPortalBetweenTwoFlipRoomsIsOpen(TRVersion.Game version)
    {
        // The flip closes the hole in the floor of the hall. With another flip map of its own the cellar can be under the closed floor in both states, so the portal is never open.
        var builder = new LevelBuilder(version);
        RoomBuilder hall = builder.AddRoom("Hall", 8, 6);
        RoomBuilder cellar = builder.AddRoom("Cellar", 6, 6, new VectorInt3(1, -8 * Click, 0), ceiling: 8 * Click);
        hall.Portal(new RectangleInt2(3, 1, 4, 4), PortalDirection.Floor, cellar.Room);
        builder.AddFlipRoom(hall.Room, 1).Floor(new RectangleInt2(3, 1, 4, 4), Click);
        RoomBuilder cellarFlipped = builder.AddFlipRoom(cellar.Room, 1);
        Level level = builder.Build();
        PathfindingPreview together = PathfindingPreview.Build(level);

        cellar.Room.AlternateGroup = cellarFlipped.Room.AlternateGroup = 2;
        PathfindingPreview apart = PathfindingSnapshot.Take(level).Build(together);

        Assert.AreNotEqual(FloorAt(together), FloorAt(apart));
        Assert.AreEqual(0, FloorAt(apart));

        int FloorAt(PathfindingPreview preview)
            => preview.FloorOf(preview.Data.Boxes[preview.BoxAt(hall.Room, 3, 2)]);
    }

    private static RectangleInt2 One(int x, int z)
        => new(x, z, x, z);

    private static void SetOpacity(PortalInstance portal, PortalOpacity opacity)
        => portal.Opacity = portal.FindOppositePortal(portal.Room).Opacity = opacity;

    // The data as the compiler makes it: the generator runs on the rooms of the level themselves.
    private static PathfindingData DataOf(Level level)
        => PathfindingGenerator.Generate(PathfindingPreview.RoomsInEngineOrder(level), PathfindingRules.ForGame(level.Settings.GameVersion), new CollectingProgressReporter());

    // The whole result, so that two of one level can be compared.
    private static string TextOf(PathfindingData data)
    {
        var lines = new List<string>();

        for (int index = 0; index < data.Boxes.Count; index++)
        {
            PathfindingBox box = data.Boxes[index];
            IEnumerable<int> zones = new[] { false, true }.SelectMany(flipped => Enumerable.Range(0, 5).Select(zone => data.Zone(zone, flipped, index)));

            lines.Add(string.Join(" ", box.Room.Name, box.Xmin, box.Xmax, box.Zmin, box.Zmax, box.Height, box.Water, box.Shallow, box.Slope, box.Monkey, box.Blockable, box.Flipped, box.Unflipped, box.OverlapIndex)
                + " zones " + string.Join(" ", zones));
        }

        foreach (Room room in data.Rooms)
            lines.Add(room.Name + ": " + string.Join(" ", Enumerable.Range(0, room.NumXSectors).SelectMany(x => Enumerable.Range(0, room.NumZSectors).Select(z => data.SectorBox(room, x, z)))));

        return string.Join("\n", lines.Concat(data.Overlaps.Select(static overlap => overlap.ToString())));
    }

    private sealed class Scene
    {
        public Scene()
        {
            Builder = new LevelBuilder(TRVersion.Game.TombEngine);
            Hall = Builder.AddRoom("Hall", 10, 9);
            Side = Builder.AddRoom("Side", 6, 9, new VectorInt3(8, 0, 0));
            Cellar = Builder.AddRoom("Cellar", 6, 5, new VectorInt3(2, -4 * Click, 0), ceiling: 4 * Click);
            Apart = Builder.AddRoom("Apart", 5, 5, new VectorInt3(20, 0, 0));

            Hall.FloorCorners(2, 6, Click, Click, 0, Click, DiagonalSplit.XnZp);
            Hall.CeilingCorners(2, 6, 7 * Click, 7 * Click, 8 * Click, 7 * Click, DiagonalSplit.XnZp);
            Hall.FloorCorners(4, 6, Click, 0, 0, 0);
            WallPortal = Hall.Portal(new RectangleInt2(9, 1, 9, 3), PortalDirection.WallPositiveX, Side.Room);
            FloorPortal = Hall.Portal(new RectangleInt2(4, 1, 5, 3), PortalDirection.Floor, Cellar.Room);
            HallFlipped = Builder.AddFlipRoom(Hall.Room, 1);
            Builder.AddFlipRoom(Cellar.Room, 1);
            Ghost = Hall.GhostBlock(6, 6, new SectorSurface { XnZp = Click, XpZp = Click, XpZn = Click, XnZn = Click }, default);
            Level = Builder.Build();
        }

        public LevelBuilder Builder { get; }

        public Level Level { get; }

        public RoomBuilder Hall { get; }

        public RoomBuilder HallFlipped { get; }

        public RoomBuilder Side { get; }

        public RoomBuilder Cellar { get; }

        public RoomBuilder Apart { get; }

        public GhostBlockInstance Ghost { get; }

        public PortalInstance WallPortal { get; }

        public PortalInstance FloorPortal { get; }

        public void ReplaceApart()
        {
            int slot = Array.IndexOf(Level.Rooms, Apart.Room);

            Level.Rooms[slot] = null;
            Builder.AddRoom("Apart", 5, 5, Apart.Room.Position, slot);
        }

        public Sector HallSector(int x, int z)
            => Hall.Room.Sectors[x, z];
    }
}
