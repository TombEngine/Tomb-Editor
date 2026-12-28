using System.Numerics;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The sectors that extensions read: their shape, their flags, and the names of their faces.
/// </summary>
[TestClass]
public sealed class SectorReaderTests
{
    private const int Click = 256;

    [TestMethod]
    public void AnExtensionReadsTheShapeAndTheFlags()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room room = level.Rooms[0];
        Sector sector = room.Sectors[2, 3];

        (sector.Floor.XnZp, sector.Floor.XpZp, sector.Floor.XpZn, sector.Floor.XnZn) = (1, 2, 3, 5);
        sector.ExtraFloorSplits.Add(new SectorSplit(-1, -2, -3, -4));
        sector.ExtraFloorSplits.Add(new SectorSplit(-Click));
        sector.Ceiling.DiagonalSplit = DiagonalSplit.XpZn;
        sector.Ceiling.SetStepDiagonal(3000, 3001);
        sector.Flags = SectorFlags.DeathLava | SectorFlags.ClimbPositiveX;
        sector.ForceFloorSolid = true;

        room.Sectors[3, 3].Type = SectorType.Wall;
        room.Sectors[4, 3].Type = SectorType.Wall;
        room.Sectors[4, 3].Floor.DiagonalSplit = room.Sectors[4, 3].Ceiling.DiagonalSplit = DiagonalSplit.XnZp;

        RoomSectors sectors = Read(level, room);
        LevelSector read = sectors[2, 3];

        Assert.AreEqual((room.NumXSectors, room.NumZSectors, room.NumXSectors * room.NumZSectors), (sectors.Width, sectors.Length, sectors.Sectors.Count));
        Assert.IsTrue(sectors.Sectors.Index().All(entry => (entry.Item.X, entry.Item.Z) == (entry.Index / sectors.Length, entry.Index % sectors.Length)));
        Assert.AreEqual((2, 3, new CornerHeights(1, 2, 3, 5)), (read.X, read.Z, read.Floor.Heights));
        Assert.AreEqual((5, 1), (read.Floor.Heights.Highest, read.Floor.Heights.Lowest));
        CollectionAssert.AreEqual(new CornerHeights[] { new(-1, -2, -3, -4), new(-Click) }, read.Floor.Splits.ToArray());
        Assert.AreEqual((SectorCorner.None, null), (read.Floor.Diagonal, read.Floor.Step));
        Assert.AreEqual((SectorCorner.SouthEast, new StepEnds(3000, 3001), SurfaceFold.None), (read.Ceiling.Diagonal, read.Ceiling.Step, read.Ceiling.Fold));
        Assert.AreEqual(LevelSectorFlags.Death | LevelSectorFlags.ClimbEast | LevelSectorFlags.SolidFloor, read.Flags);

        CollectionAssert.AreEqual(
            new[] { LevelSectorKind.Border, LevelSectorKind.Floor, LevelSectorKind.Wall, LevelSectorKind.DiagonalWall }, new[] { sectors[0, 3], read, sectors[3, 3], sectors[4, 3] }.Select(static place => place.Kind).ToArray());

        Assert.ThrowsException<ArgumentOutOfRangeException>(() => sectors[2, room.NumZSectors]);
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => sectors[-1, 3]);
        Assert.IsNull(new SectorReader(new LevelIds()).Read(level, new RoomId(-1), 0));
    }

    [TestMethod]
    public void EachFlagHasAName_AndComesBack()
    {
        SectorFlags[] flags = [.. Enum.GetValues<SectorFlags>().Where(static flag => BitOperations.IsPow2((int)flag))];

        Assert.AreEqual(12, flags.Length);

        foreach (SectorFlags flag in flags)
        {
            var sector = new Sector(0, 0) { Flags = flag };
            LevelSectorFlags read = SectorShapes.GetFlags(sector);

            Assert.AreNotEqual(LevelSectorFlags.None, read, flag.ToString());

            SectorShapes.SetFlags(sector, read | LevelSectorFlags.SolidFloor);
            Assert.AreEqual((flag, true), (sector.Flags, sector.ForceFloorSolid), "It has the flag already, so it stays.");

            SectorShapes.SetFlags(sector, LevelSectorFlags.None);
            Assert.AreEqual((SectorFlags.None, false), (sector.Flags, sector.ForceFloorSolid));

            SectorShapes.SetFlags(sector, read);
            Assert.AreEqual(read == LevelSectorFlags.Death ? SectorFlags.DeathFire : flag, sector.Flags);
        }
    }

    [TestMethod]
    public void EachWallHasItsOwnName()
    {
        SectorFace[] walls = [.. Enum.GetValues<SectorFace>().Where(static face => face != SectorFace.Count && face.IsWall())];
        LevelFace[] names = [.. walls.Select(static face => SectorFaces.GetName(new RoomFaces(), default, face)).OfType<LevelFace>()];

        Assert.AreEqual(walls.Length, names.Distinct().Count());
        Assert.AreEqual(LevelFace.Wall(SectorSide.North, WallPart.BelowFloor, 1), names[Array.IndexOf(walls, SectorFace.Wall_PositiveZ_Floor2)]);
        Assert.AreEqual(LevelFace.Wall(SectorSide.West, WallPart.AboveCeiling, 8), names[Array.IndexOf(walls, SectorFace.Wall_NegativeX_Ceiling9)]);
        Assert.AreEqual(LevelFace.Wall(SectorSide.DiagonalBack, WallPart.BelowFloor), names[Array.IndexOf(walls, SectorFace.Wall_Diagonal_QA_Reverse)]);

        Assert.ThrowsException<ArgumentOutOfRangeException>(static () => LevelFace.Wall(SectorSide.North, WallPart.BelowFloor, 9));
        Assert.ThrowsException<ArgumentOutOfRangeException>(static () => LevelFace.Wall(SectorSide.North, WallPart.Middle, 1));
        Assert.ThrowsException<ArgumentOutOfRangeException>(static () => LevelFace.Wall(SectorSide.DiagonalBack, WallPart.Middle));
        Assert.ThrowsException<ArgumentOutOfRangeException>(static () => LevelFace.FloorHalf(SectorCorner.None));
    }

    /// <summary>Compares the names with where the faces really are, in a room of random shapes.</summary>
    [TestMethod]
    public void TheNamesOfTheFacesTellWhereTheyAre()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        Room room = level.Rooms[0] = new Room(level, 20, 20, Vector3.One, "Dunes");
        var texture = new LevelTexture(level.Settings, Path.Combine(Path.GetTempPath(), "Sand.png"));

        level.Settings.Textures.Add(texture);
        Shape(room, new Random(7));
        room.Rebuild(relight: false);

        // A texture of its own for each face.
        foreach ((int index, RoomFace drawn) in room.Drawn.Faces.Index())
        {
            var area = new TextureArea { Texture = texture, TexCoord1 = new Vector2(0, index + 1), TexCoord2 = new Vector2(1, index + 1), TexCoord3 = new Vector2(1, index + 1), BlendMode = BlendMode.Additive };

            Assert.IsTrue(drawn.Id.TryGetSector(out SectorFaceIdentity place));
            room.Sectors[place.Position.X, place.Position.Y].SetFaceTexture(place.Face, area);
            room.Drawn.SetTexture(drawn.Id, area);
        }

        RoomSectors sectors = Read(level, room);
        HashSet<LevelFace> met = [];
        int count = 0;

        foreach (LevelSector sector in sectors.Sectors)
        {
            Assert.AreEqual(sector.Faces.Count, sector.Faces.Select(static face => face.Face).Distinct().Count());

            foreach (FaceTexture face in sector.Faces)
            {
                RoomFace drawn = room.Drawn.Faces[(int)(face.Texture ?? throw new AssertFailedException()).Corner2.Y - 1];
                Vector3[] corners = [.. Enumerable.Range(0, room.Drawn.CornerCount(drawn)).Select(number => room.Drawn.Positions[room.Drawn.Corner(drawn, number)] - new Vector3(sector.X * 1024, 0, sector.Z * 1024))];

                Assert.AreEqual((texture.Path, "Additive", true), (face.Texture.File, face.Texture.Blend, face.IsFitted));
                AssertPlace(sector, face.Face, corners);
                Assert.IsTrue(drawn.Id.TryGetSector(out SectorFaceIdentity place));
                CollectionAssert.AreEqual(new[] { place.Face }, SectorFaces.Find(room.Drawn, sector.X, sector.Z, face.Face, isOne: true).ToArray());
                met.Add(face.Face);
                count++;
            }
        }

        Assert.AreEqual(room.Drawn.Faces.Count, count);

        // Both whole surfaces and all halves, and five sides with three parts and a split above and below.
        Assert.AreEqual(10, met.Count(static face => face.Kind != LevelFaceKind.Wall));
        Assert.AreEqual(25, met.Count(static face => face.Kind == LevelFaceKind.Wall && face.Side != SectorSide.DiagonalBack));
    }

    [TestMethod]
    public void AFaceWithoutATexture_AndAnInvisibleOne()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room room = level.Rooms[0];

        room.Sectors[1, 1].SetFaceTexture(SectorFace.Floor, TextureArea.Invisible);
        room.Rebuild(relight: false);

        IReadOnlyList<FaceTexture> faces = Read(level, room)[1, 1].Faces;

        CollectionAssert.AreEquivalent(new[] { LevelFace.Floor, LevelFace.Ceiling }, faces.Select(static face => face.Face).ToArray());
        Assert.AreEqual(new PickedTexture((string?)null), faces.Single(static face => face.Face == LevelFace.Floor).Texture);
        Assert.IsNull(faces.Single(static face => face.Face == LevelFace.Ceiling).Texture);
        Assert.AreEqual(0, SectorFaces.Find(room.Drawn, 1, 1, LevelFace.FloorHalf(SectorCorner.NorthEast), isOne: false).Count, "The floor is one face.");
    }

    [TestMethod]
    public void AnExtensionReadsThePortals()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room below = level.Rooms[0];
        Room above = level.Rooms[1] = new Room(level, 20, 20, Vector3.One, "Above") { Position = below.Position + new VectorInt3(0, below.GetHighestCorner(), 0) };
        var ids = new LevelIds();
        var portal = new PortalInstance(new RectangleInt2(2, 2, 3, 3), PortalDirection.Ceiling, above);

        below.AddObject(level, portal);
        level.ExistingRooms.ToList().ForEach(static room => room.Rebuild(relight: false));

        LevelSector sector = Read(level, below, ids)[2, 3];

        Assert.AreEqual((null, ids.GetId(portal), null), (sector.FloorPortal, sector.CeilingPortal, sector.WallPortal));
        CollectionAssert.AreEqual(new[] { LevelFace.Floor }, sector.Faces.Select(static face => face.Face).ToArray(), "The portal takes the place of the ceiling.");
        Assert.AreEqual(ids.GetId(above.Portals.Single()), Read(level, above, ids)[2, 3].FloorPortal);
        Assert.IsNull(Read(level, below, ids)[4, 3].CeilingPortal);
    }

    private static RoomSectors Read(Level level, Room room, LevelIds? ids = null)
    {
        ids ??= new LevelIds();

        RoomSectors sectors = new SectorReader(ids).Read(level, ids.GetId(room), 12) ?? throw new AssertFailedException();

        Assert.AreEqual((ids.GetId(room), 12L), (sectors.Room, sectors.Revision));
        return sectors;
    }

    private static void Shape(Room room, Random random)
    {
        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                Sector sector = room.Sectors[x, z];
                var split = (DiagonalSplit)random.Next(5);
                int type = random.Next(6);

                for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
                {
                    sector.Floor.SetHeight(corner, random.Next(4) == 0 ? Click : Click * random.Next(4));
                    sector.Ceiling.SetHeight(corner, Click * random.Next(12, 16));
                }

                if (random.Next(3) == 0)
                    sector.Floor.SetHeight(Click);

                if (random.Next(3) == 0)
                    sector.Ceiling.SetHeight(Click * 14);

                if (type < 2)
                    sector.Type = SectorType.Wall;

                // A diagonal wall has the same diagonal above and below.
                if (type is 1 or 2)
                    sector.Floor.DiagonalSplit = sector.Ceiling.DiagonalSplit = split;

                sector.ExtraFloorSplits.Add(new SectorSplit(Click / 2));
                sector.ExtraCeilingSplits.Add(new SectorSplit(Click * 14 + 64));
                sector.FixHeights();
            }
        }
    }

    private static void AssertPlace(LevelSector sector, LevelFace face, Vector3[] corners)
    {
        float Lowest(Func<Vector3, float> get) => corners.Min(get);
        float Highest(Func<Vector3, float> get) => corners.Max(get);
        string message = $"{sector.X}, {sector.Z}: {face}";

        if (face.Kind != LevelFaceKind.Wall)
        {
            LevelSurface surface = face.Kind == LevelFaceKind.Floor ? sector.Floor : sector.Ceiling;

            if (face.Half == SectorCorner.None)
            {
                Assert.AreEqual((4, SurfaceFold.None, SectorCorner.None), (corners.Length, surface.Fold, surface.Diagonal), message);
                Assert.AreEqual((surface.Heights.Highest, surface.Heights.Lowest), ((int)Highest(static corner => corner.Y), (int)Lowest(static corner => corner.Y)), message);
                return;
            }

            // Only the corner across is missing, and the halves of a fold are on both sides of it.
            Vector2 missing = new Vector2(1024) - GetPlace(face.Half);
            Assert.AreEqual(3, corners.Length, message);
            Assert.IsFalse(corners.Any(corner => new Vector2(corner.X, corner.Z) == missing), message);
            Assert.AreEqual(GetHeight(surface.Heights, face.Half), (int)corners.Single(corner => new Vector2(corner.X, corner.Z) == GetPlace(face.Half)).Y, message);

            if (surface.Fold != SurfaceFold.None)
                Assert.AreEqual(surface.Fold == SurfaceFold.SouthWestToNorthEast, face.Half is SectorCorner.NorthWest or SectorCorner.SouthEast, message);

            return;
        }

        bool isThere = face.Side switch
        {
            SectorSide.North => Lowest(static corner => corner.Z) == 1024,
            SectorSide.South => Highest(static corner => corner.Z) == 0,
            SectorSide.East => Lowest(static corner => corner.X) == 1024,
            SectorSide.West => Highest(static corner => corner.X) == 0,
            _ => corners.All(static corner => corner.X == corner.Z || corner.X == 1024 - corner.Z || corner.X is > 0 and < 1024)
        };

        Assert.IsTrue(isThere, message);

        if (face.Part == WallPart.BelowFloor)
        {
            Assert.IsTrue(Highest(static corner => corner.Y) <= (face.Split == 0 ? sector.Floor.Heights.Highest : sector.Floor.Splits[face.Split - 1].Highest), message);
        }
        else if (face.Part == WallPart.AboveCeiling)
        {
            Assert.IsTrue(Lowest(static corner => corner.Y) >= (face.Split == 0 ? sector.Ceiling.Heights.Lowest : sector.Ceiling.Splits[face.Split - 1].Lowest), message);
        }
        else
        {
            Assert.AreNotEqual(LevelSectorKind.Floor, sector.Kind, message);
        }
    }

    private static Vector2 GetPlace(SectorCorner corner) => corner switch
    {
        SectorCorner.NorthWest => new Vector2(0, 1024),
        SectorCorner.NorthEast => new Vector2(1024, 1024),
        SectorCorner.SouthEast => new Vector2(1024, 0),
        _ => new Vector2(0, 0)
    };

    private static int GetHeight(CornerHeights heights, SectorCorner corner) => corner switch
    {
        SectorCorner.NorthWest => heights.NorthWest,
        SectorCorner.NorthEast => heights.NorthEast,
        SectorCorner.SouthEast => heights.SouthEast,
        _ => heights.SouthWest
    };
}
