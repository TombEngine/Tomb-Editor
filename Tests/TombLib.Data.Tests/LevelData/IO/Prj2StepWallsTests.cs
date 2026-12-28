using System.IO;
using System.Numerics;
using System.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>
/// The walls between the two halves of a diagonal step or wall in a PRJ2 file: the one that faces the main half and the parts that extra splits cut are drawn after loading as they were
/// before saving, each with its texture, whatever stands beside the sector.
/// </summary>
[TestClass]
public class Prj2StepWallsTests
{
    private const string FileName = "stepwalls.prj2";
    private const int Click = Level.FullClickHeight;

    // The sector in the middle of a room of three by three sectors inside its walls.
    private const int Middle = 2;

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheWallPastAFlatStepHalfComesBack(bool isFloor)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (SectorEdge corner in Ends(split))
            {
                // By hand: a step of four clicks, and one corner of its main half moved seven clicks toward the step half. The other end meets the step half in the second shape.
                foreach (int mainHalf in new[] { 4, 0 })
                {
                    (Level level, Room room) = CreateRoom();
                    Sector sector = room.Sectors[Middle, Middle];
                    MakeStep(sector, isFloor, split, mainHalf, stepHalf: 0);
                    room.ChangeSectorHeight(Middle, Middle, isFloor ? SectorVerticalPart.QA : SectorVerticalPart.WS, corner, isFloor ? -7 * Click : 7 * Click);
                    sector.FixHeights();
                    room.BuildGeometry();

                    SectorFace face = isFloor ? SectorFace.Wall_Diagonal_QA_Reverse : SectorFace.Wall_Diagonal_WS_Reverse;
                    Assert.IsTrue(room.IsFaceDefined(Middle, Middle, face), $"{split}, {corner}, {mainHalf}: the wall is there.");

                    AssertTheFacesComeBack(level, $"{split}, {corner}, {mainHalf}");
                }
            }
        }
    }

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(true, true)]
    [DataRow(false, false)]
    [DataRow(false, true)]
    public void SplitsThatCutOnlyTheWallOfTheStepComeBack(bool isFloor, bool isWall)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (bool isWalledIn in new[] { false, true })
            {
                (Level level, Room room) = CreateRoom();
                Sector sector = room.Sectors[Middle, Middle];
                MakeStep(sector, isFloor, split, mainHalf: 8, stepHalf: 0);
                AddSplit(sector, isFloor, 6);
                AddSplit(sector, isFloor, 4);

                if (isWall)
                {
                    sector.Type = SectorType.Wall;
                    sector.Floor.DiagonalSplit = sector.Ceiling.DiagonalSplit = split;
                }

                SurroundWith(room, isFloor, 8, isWalledIn);
                room.BuildGeometry();
                Assert.IsTrue(room.IsFaceDefined(Middle, Middle, isFloor ? SectorFace.Wall_Diagonal_Floor3 : SectorFace.Wall_Diagonal_Ceiling3), $"{split}: the second split cuts the wall.");

                Level loaded = AssertTheFacesComeBack(level, $"{split}, walled in {isWalledIn}");
                Assert.AreEqual(2, SplitsOf(loaded.Rooms[0]!.Sectors[Middle, Middle], isFloor).Count);
            }
        }
    }

    // Files of older versions can hold a split that stayed where it was when the main half went down past it, and one past the split before it. Loading does not move them.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void SplitsPastTheLineBeforeThemComeBack(bool isFloor)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (SectorEdge corner in Ends(split))
            {
                (Level level, Room room) = CreateRoom();
                Sector sector = room.Sectors[Middle, Middle];
                MakeStep(sector, isFloor, split, mainHalf: 8, stepHalf: 0);
                SurroundWith(room, isFloor, 12, isWalledIn: false);

                // The first one is drawn in the place of the main half, the third one in the place of the second.
                foreach (int height in new[] { 10, 4, 6 })
                {
                    AddSplit(sector, isFloor, height == 4 ? 4 : -2);

                    if (height != 4)
                        SplitsOf(sector, isFloor)[^1].SetEdge(corner, Height(height, isFloor));
                }

                room.BuildGeometry();
                Assert.IsTrue(room.IsFaceDefined(Middle, Middle, isFloor ? SectorFace.Wall_Diagonal_Floor4 : SectorFace.Wall_Diagonal_Ceiling4), $"{split}, {corner}: the third split draws the wall.");

                Level loaded = AssertTheFacesComeBack(level, $"{split}, {corner}");
                Assert.AreEqual(3, SplitsOf(loaded.Rooms[0]!.Sectors[Middle, Middle], isFloor).Count, $"{split}, {corner}");
            }
        }
    }

    // The same on an outer wall of the main half: one end of the main half went below a flat step half and below the split, which stayed.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ASplitLeftPastOneEndOfTheMainHalfComesBack(bool isFloor)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (SectorEdge corner in Ends(split))
            {
                (Level level, Room room) = CreateRoom();
                Sector sector = room.Sectors[Middle, Middle];
                MakeStep(sector, isFloor, split, mainHalf: 8, stepHalf: 4);
                (isFloor ? ref sector.Floor : ref sector.Ceiling).SetHeight(corner, Height(2, isFloor));
                AddSplit(sector, isFloor, 5);
                SurroundWith(room, isFloor, 5, isWalledIn: false);

                Level loaded = AssertTheFacesComeBack(level, $"{split}, {corner}");
                Assert.AreEqual(1, SplitsOf(loaded.Rooms[0]!.Sectors[Middle, Middle], isFloor).Count, $"{split}, {corner}");
            }
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void SplitsThatCutNoWallAreLeftOut(bool isFloor)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            (Level level, Room room) = CreateRoom();
            Sector sector = room.Sectors[Middle, Middle];
            MakeStep(sector, isFloor, split, mainHalf: 8, stepHalf: 2);

            // One cuts the wall of the step, one lies at its foot and one lies below it.
            AddSplit(sector, isFloor, 4);
            AddSplit(sector, isFloor, 2);
            AddSplit(sector, isFloor, 1);

            SurroundWith(room, isFloor, 8, isWalledIn: false);
            Level loaded = AssertTheFacesComeBack(level, $"{split}");
            Assert.AreEqual(1, SplitsOf(loaded.Rooms[0]!.Sectors[Middle, Middle], isFloor).Count, $"{split}");

            // A split that is past the tilted step half at one end and behind it at the other cuts nothing, because the halves do not cross.
            SplitsOf(sector, isFloor).Clear();
            AddSplit(sector, isFloor, 3);
            (isFloor ? ref sector.Floor : ref sector.Ceiling).SetStepDiagonal(Height(2, isFloor), Height(4, isFloor));
            loaded = AssertTheFacesComeBack(level, $"{split}, tilted");
            Assert.AreEqual(0, SplitsOf(loaded.Rooms[0]!.Sectors[Middle, Middle], isFloor).Count, $"{split}, tilted");

            // The same sector without the step has no wall at all.
            AddSplit(sector, isFloor, 2);
            (isFloor ? ref sector.Floor : ref sector.Ceiling).DiagonalSplit = DiagonalSplit.None;
            room.BuildGeometry();
            loaded = Load(Save(level));
            Assert.AreEqual(0, SplitsOf(loaded.Rooms[0]!.Sectors[Middle, Middle], isFloor).Count, $"{split}");
        }
    }

    // Random shapes of a sector and of what is beside it, all of which the height rules of the editor allow.
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    public void EveryShapeComesBack(int seed)
    {
        const int Rooms = 300;

        var random = new Random(seed);
        var shapes = new RandomRooms(seed, maxSplits: 3);

        for (int i = 0; i < Rooms; i++)
        {
            Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
            level.Rooms[0] = null;
            Room room = shapes.Create(level, 0, 0);
            ShapeByHand(room, random);
            AssertTheFacesComeBack(level, $"Room {i} of seed {seed}");
        }
    }

    // The same beside a portal, where the splits and the heights of the room behind it count, also when one of the rooms or both have a flip room.
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public void EveryShapeComesBackBesideAPortal(bool isLeftFlipped, bool isRightFlipped)
    {
        const int Levels = 300;

        var random = new Random(5);
        var shapes = new RandomRooms(seed: 5, maxSplits: 3);

        for (int i = 0; i < Levels; i++)
        {
            bool hasSteps = i % 2 == 0;
            bool isAlongX = random.Next(2) == 0;
            const int Last = RandomRooms.Size - 1;

            var builder = new LevelBuilder(TRVersion.Game.TombEngine);
            Room left = shapes.Create(builder.Level, 0, 0);
            Room right = isAlongX ? shapes.Create(builder.Level, Last - 1, 0) : shapes.Create(builder.Level, 0, Last - 1);
            right.Position += new VectorInt3(0, random.Next(-2, 3) * Click, 0);

            foreach (Room room in new[] { left, right })
                Shape(room, hasSteps);

            left.AddObject(builder.Level, isAlongX
                ? new PortalInstance(new RectangleInt2(Last, 1, Last, Last - 1), PortalDirection.WallPositiveX, right)
                : new PortalInstance(new RectangleInt2(1, Last, Last - 1, Last), PortalDirection.WallPositiveZ, right));

            // Half of the walls had splits of their own before they got the portal.
            foreach (Sector sector in new[] { left, right }.SelectMany(static room => room.Sectors.Cast<Sector>()).Where(static sector => sector.WallPortal is not null))
            {
                if (random.Next(2) == 0)
                    continue;

                sector.ExtraFloorSplits.Clear();
                sector.ExtraCeilingSplits.Clear();
            }

            foreach ((Room room, bool isFlipped) in new[] { (left, isLeftFlipped), (right, isRightFlipped) })
            {
                if (!isFlipped)
                    continue;

                room.BuildGeometry();
                Room flipped = builder.AddFlipRoom(room, 1).Room;

                foreach (Sector sector in Inside(flipped))
                    shapes.Shape(sector);

                Shape(flipped, hasSteps);
            }

            AssertTheFacesComeBack(builder.Build(), $"Level {i}");
        }

        void Shape(Room room, bool hasSteps)
        {
            if (!hasSteps)
            {
                foreach (Sector sector in Inside(room))
                {
                    sector.Floor.DiagonalSplit = sector.Ceiling.DiagonalSplit = DiagonalSplit.None;
                    sector.Floor.JoinStepHalf();
                    sector.Ceiling.JoinStepHalf();
                }
            }

            ShapeByHand(room, random);
        }
    }

    // Moves single corners, as the arrows of the selection do, and the sectors beside the middle one, so that they are often past the halves of its steps.
    private static void ShapeByHand(Room room, Random random)
    {
        foreach (Sector sector in Inside(room))
        {
            for (int moves = random.Next(3); moves > 0; moves--)
            {
                var corner = (SectorEdge)random.Next((int)SectorEdge.Count);
                bool isFloor = random.Next(2) == 0;
                ref SectorSurface surface = ref isFloor ? ref sector.Floor : ref sector.Ceiling;
                surface.SetHeight(corner, surface.GetHeight(corner) + random.Next(-8, 9) * Click);

                // A step half that nobody moved for itself is flat.
                if (random.Next(2) == 0)
                    surface.JoinStepHalf();

                sector.FixHeights(isFloor ? SectorVerticalPart.QA : SectorVerticalPart.WS);
            }

            sector.FixHeights();
        }

        if (random.Next(2) == 0)
            SurroundWith(room, isFloor: random.Next(2) == 0, random.Next(16), isWalledIn: random.Next(4) == 0);
    }

    private static void MakeStep(Sector sector, bool isFloor, DiagonalSplit split, int mainHalf, int stepHalf)
    {
        ref SectorSurface surface = ref isFloor ? ref sector.Floor : ref sector.Ceiling;
        surface.SetHeight(Height(mainHalf, isFloor));
        surface.DiagonalSplit = split;
        surface.SetHeight(split.GetApex(), Height(stepHalf, isFloor));
    }

    private static void AddSplit(Sector sector, bool isFloor, int height)
        => SplitsOf(sector, isFloor).Add(new SectorSplit(Height(height, isFloor)));

    // Heights from the lowest floor, or from the highest ceiling down.
    private static int Height(int clicks, bool isFloor)
        => (isFloor ? clicks : 20 - clicks) * Click;

    private static List<SectorSplit> SplitsOf(Sector sector, bool isFloor)
        => isFloor ? sector.ExtraFloorSplits : sector.ExtraCeilingSplits;

    private static void SurroundWith(Room room, bool isFloor, int height, bool isWalledIn)
    {
        foreach (Sector sector in new[] { room.Sectors[Middle - 1, Middle], room.Sectors[Middle + 1, Middle], room.Sectors[Middle, Middle - 1], room.Sectors[Middle, Middle + 1] })
        {
            sector.Type = isWalledIn ? SectorType.Wall : SectorType.Floor;
            sector.Floor.DiagonalSplit = sector.Ceiling.DiagonalSplit = DiagonalSplit.None;
            sector.Floor.JoinStepHalf();
            sector.Ceiling.JoinStepHalf();
            (isFloor ? ref sector.Floor : ref sector.Ceiling).SetHeight(Height(height, isFloor));
            sector.FixHeights();
        }
    }

    private static SectorEdge[] Ends(DiagonalSplit split)
    {
        (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = split.GetDiagonalCorners();
        return [atLowXEnd, atHighXEnd];
    }

    private static (Level Level, Room Room) CreateRoom()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        Room room = builder.AddRoom("Steps", 5, 5, slot: 0, ceiling: 20 * Click).Room;

        return (builder.Level, room);
    }

    // Gives every face a texture of its own, saves, loads and compares what is drawn.
    private static Level AssertTheFacesComeBack(Level level, string shape)
    {
        var texture = new LevelTexture();
        level.Settings.Textures.Add(texture);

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

        Level loaded = Load(Save(level));

        for (int i = 0; i < level.Rooms.Length; i++)
        {
            if (level.Rooms[i] is not { } room)
                continue;

            loaded.Rooms[i]!.BuildGeometry();
            Dictionary<VectorInt2, string> before = Describe(room);
            Dictionary<VectorInt2, string> after = Describe(loaded.Rooms[i]!);

            foreach (VectorInt2 position in before.Keys)
                Assert.AreEqual(before[position], after[position], $"{shape}, {position}: {SectorText.Describe(room.Sectors[position.X, position.Y])}");
        }

        return loaded;
    }

    // The heights of the halves of each sector and its faces, with their corners and textures.
    private static Dictionary<VectorInt2, string> Describe(Room room)
    {
        RoomGeometry geometry = room.RoomGeometry;
        var sectors = new Dictionary<VectorInt2, string>();

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                Sector sector = room.Sectors[x, z];
                sectors[new VectorInt2(x, z)] = $"{sector.Type} floor {Text(sector.Floor)} ceiling {Text(sector.Ceiling)}";
            }
        }

        foreach ((SectorFaceIdentity face, VertexRange range) in geometry.VertexRangeLookup)
        {
            IEnumerable<string> corners = Enumerable.Range(range.Start, range.Count).Select(i => $"{geometry.VertexPositions[i]}");
            IEnumerable<string> textures = Enumerable.Range(range.Start / 3, range.Count / 3).Select(i => geometry.TriangleTextureAreas[i]).Select(static area => $"{area.TexCoord0} {area.TexCoord1} {area.TexCoord2}");
            sectors[face.Position] += $"\n{face.Face}: {string.Join(" ", corners)} {string.Join(" ", textures)}";
        }

        return sectors;
    }

    private static string Text(SectorSurface surface)
    {
        string text = $"{surface.XnZp} {surface.XpZp} {surface.XpZn} {surface.XnZn} {surface.DiagonalSplit} {surface.SplitDirectionIsXEqualsZ}";
        return surface.DiagonalSplit == DiagonalSplit.None ? text : $"{text} {surface.GetStepDiagonal()}";
    }

    private static IEnumerable<Sector> Inside(Room room)
    {
        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
                yield return room.Sectors[x, z];
        }
    }

    private static byte[] Save(Level level)
    {
        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2(stream, level);

        return stream.ToArray();
    }

    private static Level Load(byte[] file)
    {
        using var stream = new MemoryStream(file, writable: false);

        return Prj2Loader.LoadFromPrj2(FileName, stream, null, CancellationToken.None, new Prj2Loader.Settings());
    }
}
