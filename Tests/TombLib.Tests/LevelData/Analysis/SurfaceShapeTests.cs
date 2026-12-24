using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;

namespace TombLib.Tests.LevelData.Analysis;

/// <summary>
/// The heights that <see cref="SurfaceShape"/> reads inside a sector agree with the triangles that the editor builds for the floors and ceilings, so the
/// spatial queries see the same surfaces as the user and the compiled level.
/// </summary>
[TestClass]
public class SurfaceShapeTests
{
    private static readonly SectorFace[] s_floorFaces = [SectorFace.Floor, SectorFace.Floor_Triangle2];
    private static readonly SectorFace[] s_ceilingFaces = [SectorFace.Ceiling, SectorFace.Ceiling_Triangle2];

    [TestMethod]
    public void EveryFloorAndCeilingTriangleOfTheGeometry_LiesOnTheSurfaceThatTheShapeReads()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Shapes", 10, 4);

        // Slopes on both diagonals, a twisted surface with its split toggled, diagonal steps at every corner and a diagonal wall.
        room.FloorCorners(1, 1, xnZp: 0, xpZp: 256, xpZn: 768, xnZn: 512)
            .FloorCorners(2, 1, xnZp: 512, xpZp: 0, xpZn: 256, xnZn: 1024, splitToggled: true)
            .FloorCorners(3, 1, xnZp: 1024, xpZp: 0, xpZn: 0, xnZn: 0, split: DiagonalSplit.XnZp)
            .FloorCorners(4, 1, xnZp: 0, xpZp: 768, xpZn: 256, xnZn: 0, split: DiagonalSplit.XpZp)
            .FloorCorners(5, 1, xnZp: 512, xpZp: 0, xpZn: 1024, xnZn: 0, split: DiagonalSplit.XpZn)
            .FloorCorners(6, 1, xnZp: 0, xpZp: 512, xpZn: 0, xnZn: 768, split: DiagonalSplit.XnZn)
            .CeilingCorners(1, 2, xnZp: 3072, xpZp: 2560, xpZn: 2816, xnZn: 3072)
            .CeilingCorners(2, 2, xnZp: 2048, xpZp: 3072, xpZn: 3072, xnZn: 3072, split: DiagonalSplit.XnZp)
            .DiagonalWall(7, 2, DiagonalSplit.XpZn);

        builder.Build();
        Room built = room.Room;
        int checkedTriangles = 0;

        foreach ((SectorFaceIdentity face, VertexRange range) in built.RoomGeometry.VertexRangeLookup)
        {
            bool floor = s_floorFaces.Contains(face.Face);

            if (!floor && !s_ceilingFaces.Contains(face.Face))
                continue;

            var cell = new RoomCell(built, face.Position.X, face.Position.Y);
            SurfaceShape shape = floor ? cell.Floor : cell.Ceiling;

            for (int index = 0; index < range.Count; index += 3)
            {
                Vector3 centroid = (built.RoomGeometry.VertexPositions[range.Start + index]
                    + built.RoomGeometry.VertexPositions[range.Start + index + 1]
                    + built.RoomGeometry.VertexPositions[range.Start + index + 2]) / 3.0f;

                float u = centroid.X / Level.SectorSizeUnit - face.Position.X;
                float v = centroid.Z / Level.SectorSizeUnit - face.Position.Y;

                Assert.AreEqual(centroid.Y, shape.HeightAt(u, v), 0.5f, $"{face.Face} of sector ({face.Position.X}, {face.Position.Y}) at ({u:0.00}, {v:0.00}).");
                checkedTriangles++;
            }
        }

        Assert.IsTrue(checkedTriangles > 40, "The room has its floor and ceiling triangles: " + checkedTriangles);
    }

    [TestMethod]
    public void EveryTriangleOfDetachedStepHalves_OfEverySplitOnFloorsAndCeilings_LiesOnTheSurfaceThatTheShapeReads()
    {
        // Each split as a floor and a ceiling step whose step half keeps its step, is twisted, is the open half of a diagonal wall, or is flat at its apex.
        Level level = CompileLevels.Build("DetachedHalves", TRVersion.Game.TombEngine);
        var tiltedStepHalves = new HashSet<(Room, int, int, bool)>();

        foreach (Room room in level.ExistingRooms)
        {
            foreach ((SectorFaceIdentity face, VertexRange range) in room.RoomGeometry.VertexRangeLookup)
            {
                bool floor = s_floorFaces.Contains(face.Face);

                if (!floor && !s_ceilingFaces.Contains(face.Face))
                    continue;

                SectorSurface surface = floor ? room.Sectors[face.Position.X, face.Position.Y].Floor : room.Sectors[face.Position.X, face.Position.Y].Ceiling;
                SurfaceShape shape = SurfaceShape.Of(surface);

                for (int index = 0; index < range.Count; index += 3)
                {
                    Vector3 centroid = (room.RoomGeometry.VertexPositions[range.Start + index]
                        + room.RoomGeometry.VertexPositions[range.Start + index + 1]
                        + room.RoomGeometry.VertexPositions[range.Start + index + 2]) / 3.0f;

                    float u = centroid.X / Level.SectorSizeUnit - face.Position.X;
                    float v = centroid.Z / Level.SectorSizeUnit - face.Position.Y;

                    Assert.AreEqual(centroid.Y, shape.HeightAt(u, v), 0.5f, $"{room.Name}: {face.Face} of sector ({face.Position.X}, {face.Position.Y}) at ({u:0.00}, {v:0.00}).");

                    if (surface.StepHalfDetached && surface.HalfOf(face.Face) == SurfaceHalf.Step && Math.Abs(centroid.Y - shape.FlatPartHeight) > 1.0f)
                        tiltedStepHalves.Add((room, face.Position.X, face.Position.Y, floor));
                }
            }
        }

        // For each split, the floor and the ceiling of a kept step, a twisted step and a diagonal wall, and the floor under a ghost block, are tilted.
        Assert.IsTrue(tiltedStepHalves.Count >= 4 * 7, "The level has step halves that are not flat at their apex: " + tiltedStepHalves.Count);
    }

    [TestMethod]
    public void ADetachedStepHalfIsSteepWhenItTiltsByMoreThanTwoClicks_OnFloorsAndCeilingsOfEverySplit()
    {
        foreach (DiagonalSplit split in new[] { DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn })
        {
            foreach (int sign in new[] { -1, 1 })
            {
                string name = $"{split} {(sign < 0 ? "floor" : "ceiling")}";

                // The main half and the apex are level at 0; the step half falls (a floor) or rises (a ceiling) toward its diagonal corner of the higher X.
                var surface = new SectorSurface { DiagonalSplit = split };
                SurfaceShape level = SurfaceShape.Of(surface);

                surface.SetStepDiagonal(0, sign * 2 * Level.FullClickHeight);
                SurfaceShape twoClicks = SurfaceShape.Of(surface);

                surface.SetStepDiagonal(0, sign * 3 * Level.FullClickHeight);
                SurfaceShape threeClicks = SurfaceShape.Of(surface);

                Assert.IsFalse(level.IsSteep(Sector.SlopeCalculationMode.Legacy), name);
                Assert.IsFalse(twoClicks.IsSteep(Sector.SlopeCalculationMode.Legacy), name + ": two clicks is walkable.");
                Assert.IsTrue(threeClicks.IsSteep(Sector.SlopeCalculationMode.Legacy), name + ": three clicks slides, although the main half is level.");
                Assert.IsTrue(surface.HasSlope(Sector.SlopeCalculationMode.Legacy), name + ", as the editor shows it.");
                Assert.AreEqual(sign < 0 ? -768 : 0, threeClicks.Min, name);
                Assert.AreEqual(sign < 0 ? 0 : 768, threeClicks.Max, name);
            }
        }
    }

    [TestMethod]
    public void AGhostBlockMovesBothCopiesOfADiagonalCorner_SoTheDetachedStepHalfThatLaraCollidesWithTiltsWithIt()
    {
        const int Click = Level.FullClickHeight;
        var builder = new LevelBuilder(TRVersion.Game.TR4);

        // The main half is at two clicks with its corner of the higher X and lower Z, the apex (the corner of the lower X and higher Z) at 0, and the
        // step half at -1 click at its diagonal corner of the lower X and 0 at the one of the higher X.
        RoomBuilder room = builder.AddRoom("Ghost", 4, 4)
            .FloorCorners(1, 1, xnZp: 0, xpZp: 2 * Click, xpZn: 2 * Click, xnZn: 2 * Click, split: DiagonalSplit.XpZn)
            .StepHalf(1, 1, floor: true, atLowXEnd: -Click, atHighXEnd: 0);
        room.GhostBlock(1, 1, new SectorSurface { XnZp = Click, XpZp = 2 * Click, XpZn = 0, XnZn = Click }, default);
        builder.Build();

        var cell = new RoomCell(room.Room, 1, 1);

        Assert.AreEqual(new StepHalfHeights(0, 2 * Click), cell.Floor.StepHalf, "The offsets of the corners of the lower X and Z and of the higher X and Z.");
        Assert.AreEqual(Click, cell.Floor.FlatPartHeight, "The apex is offset by its own corner.");
        Assert.AreEqual(Click, cell.FloorAt(0.25f, 0.75f) - room.Room.Position.Y, 0.01f, "The step half is the plane through its three offset corners.");
    }

    [TestMethod]
    public void AGhostBlockWithUnevenOffsetsTiltsTheFlatStepHalfThatLaraCollidesWith()
    {
        const int Click = Level.FullClickHeight;
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Ghost", 4, 4)
            .FloorCorners(1, 1, xnZp: 4 * Click, xpZp: 4 * Click, xpZn: 0, xnZn: 4 * Click, split: DiagonalSplit.XnZp);

        room.GhostBlock(1, 1, new SectorSurface { XnZp = 0, XpZp = 2 * Click, XpZn = Click, XnZn = 3 * Click }, default);
        SurfaceShape collision = SurfaceShape.CollisionFloor(room.Room.Sectors[1, 1]);

        Assert.AreEqual(new StepHalfHeights(3 * Click, 2 * Click), collision.StepHalf);
        Assert.AreEqual(Click, collision.FlatPartHeight);
        Assert.AreEqual(7 * Click, collision.XnZn);

        // The drawn floor is as it was.
        Assert.IsNull(SurfaceShape.Of(room.Room.Sectors[1, 1].Floor).StepHalf);
    }

    [TestMethod]
    public void APointOnTheDiagonalOfADiagonalStepIsReadOnTheStepWhenAsked_AndOtherwiseOnTheTriangleOfTheHigherZ()
    {
        // The step corner is 1024, the two corners on the diagonal 512 and the opposite corner, the flat triangle, 0; the middle of the sector is on the diagonal.
        (SectorSurface Surface, float Default)[] steps =
        [
            (new SectorSurface { DiagonalSplit = DiagonalSplit.XnZp, XnZp = 1024, XpZp = 512, XpZn = 0, XnZn = 512 }, 512.0f),
            (new SectorSurface { DiagonalSplit = DiagonalSplit.XpZp, XnZp = 512, XpZp = 1024, XpZn = 512, XnZn = 0 }, 512.0f),
            (new SectorSurface { DiagonalSplit = DiagonalSplit.XpZn, XnZp = 0, XpZp = 512, XpZn = 1024, XnZn = 512 }, 0.0f),
            (new SectorSurface { DiagonalSplit = DiagonalSplit.XnZn, XnZp = 512, XpZp = 0, XpZn = 512, XnZn = 1024 }, 0.0f)
        ];

        foreach ((SectorSurface surface, float expected) in steps)
        {
            SurfaceShape shape = SurfaceShape.Of(surface);
            string split = surface.DiagonalSplit.ToString();

            Assert.AreEqual(0, shape.FlatPartHeight, split);
            Assert.AreEqual(512.0f, shape.HeightAt(0.5f, 0.5f, diagonalOnMainHalf: true), split + ": the step, asked for.");
            Assert.AreEqual(expected, shape.HeightAt(0.5f, 0.5f), split + ": the triangle of the higher Z holds the diagonal.");
        }
    }

    [TestMethod]
    public void TheWallHalfOfADiagonalWallIsSolid_AndTheOtherHalfIsOpenFloor()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Wall", 4, 4).DiagonalWall(1, 1, DiagonalSplit.XpZn);
        builder.Build();

        var cell = new RoomCell(room.Room, 1, 1);

        Assert.IsTrue(cell.IsSolidAt(0.9f, 0.1f), "The corner of the higher X and lower Z is the wall.");
        Assert.IsFalse(cell.IsSolidAt(0.1f, 0.9f), "The opposite corner is floor.");
    }

    [TestMethod]
    public void AGhostBlockRaisesTheFloorThatLaraCollidesWith()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Ghost", 4, 4);
        room.GhostBlock(1, 1, new SectorSurface { XnZp = 256, XpZp = 256, XpZn = 256, XnZn = 256 }, default);
        builder.Build();

        Assert.AreEqual(256.0f, new RoomCell(room.Room, 1, 1).FloorAt(0.5f, 0.5f));
        Assert.AreEqual(0.0f, new RoomCell(room.Room, 2, 1).FloorAt(0.5f, 0.5f));
    }

    [TestMethod]
    public void LaraSlidesOnATriangleTiltedByMoreThanTwoClicksAlongXOrZ_NotOnTwoClicksAlongEach()
    {
        (SectorSurface Surface, bool Steep, string Name)[] floors =
        [
            (new SectorSurface { XnZn = 0, XpZn = 512, XpZp = 1024, XnZp = 512 }, false, "Two clicks along X and two along Z"),
            (new SectorSurface { XnZn = 0, XpZn = 512, XpZp = 512, XnZp = 0 }, false, "Two clicks along X"),
            (new SectorSurface { XnZn = 0, XpZn = 768, XpZp = 768, XnZp = 0 }, true, "Three clicks along X"),
            (new SectorSurface { XnZn = 0, XpZn = 0, XpZp = 0, XnZp = 768 }, true, "One corner raised by three clicks"),
            (new SectorSurface { DiagonalSplit = DiagonalSplit.XnZp, XnZp = 0, XpZp = 1024, XpZn = 0, XnZn = 0 }, true, "A diagonal step rising along X"),
            (new SectorSurface { DiagonalSplit = DiagonalSplit.XnZp, XnZp = 0, XpZp = 0, XpZn = 1024, XnZn = 0 }, false, "A diagonal step whose main triangle is level, with the flat triangle four clicks higher")
        ];

        foreach ((SectorSurface surface, bool steep, string name) in floors)
        {
            // In whole clicks the two rules agree.
            foreach (Sector.SlopeCalculationMode rule in new[] { Sector.SlopeCalculationMode.Legacy, Sector.SlopeCalculationMode.TombEngine })
            {
                Assert.AreEqual(steep, SurfaceShape.Of(surface).IsSteep(rule), $"{name}, {rule}");
                Assert.AreEqual(steep, surface.HasSlope(rule), $"{name}, {rule}, as the editor shows it.");
            }
        }
    }

    [TestMethod]
    [DataRow(600, 0, true, false)]
    [DataRow(0, -743, true, false)]
    [DataRow(744, 0, true, true)]
    [DataRow(768, 0, true, true)]
    [DataRow(500, 600, true, true)]
    [DataRow(512, 512, false, false)]
    [DataRow(530, 530, true, true)]
    public void EveryReaderOfASlideFollowsTheRuleOfTheEngine(int riseX, int riseZ, bool slidesByClicks, bool slidesByAngle)
    {
        foreach ((TRVersion.Game game, bool slides) in new[] { (TRVersion.Game.TR4, slidesByClicks), (TRVersion.Game.TombEngine, slidesByAngle) })
        {
            var builder = new LevelBuilder(game);
            RoomBuilder room = builder.AddRoom("Slope", 3, 3);
            room.FloorCorners(1, 1, riseZ, riseX + riseZ, riseX, 0);
            builder.Build();

            Sector.SlopeCalculationMode rule = room.Room.Level.Settings.Engine.Sectors.SlideRule;
            SurfaceTriangles triangles = SurfaceTriangles.Of(room.Room, 1, 1, floor: true)!;
            int steepFaces = FaceSelector.Select(room.Room, new RectangleInt2(1, 1, 1, 1), new FaceRule(FaceSurfaces.Floor, FaceSlope.Steep)).Count;

            Assert.AreEqual(slides, room.Room.Sectors[1, 1].Floor.HasSlope(rule), $"{game}: the surface.");
            Assert.AreEqual(slides, MovementRules.IsSlope(new RoomCell(room.Room, 1, 1)), $"{game}: the routes of Lara.");
            Assert.AreEqual(slides, triangles.First.IsSteep && triangles.Second.IsSteep, $"{game}: the triangles.");
            Assert.AreEqual(slides, steepFaces > 0, $"{game}: the steep faces to texture.");
        }
    }
}
