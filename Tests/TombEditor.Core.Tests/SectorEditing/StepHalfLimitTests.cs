using TestSupport;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Utils;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// The step half of a detached diagonal split is never past the main half at both diagonal corners, whatever tool changes the sector: above it on a floor, below it on a ceiling. At one
/// corner it may be, so the halves cross in the middle of the sector, but at both it would be the step turned round, whose wall is not drawn. The step half of a diagonal wall is past it at
/// neither corner. No point of the step half passes the other surface. A flat step half that a tool moves the corners of stops there too. Each test changes random rooms with one tool.
/// </summary>
[TestClass]
public sealed class StepHalfLimitTests
{
    private const int Step = Level.FullClickHeight;

    private static readonly RectangleInt2 s_inside = new(1, 1, RandomRooms.Size - 2, RandomRooms.Size - 2);
    private static readonly SectorVerticalPart[] s_surfaces = [SectorVerticalPart.QA, SectorVerticalPart.WS];

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public void RaisingAndLowering(bool smooth, bool raiseConnectedHalves)
    {
        AssertStepsAreNotTurnedRound((room, random) =>
        {
            SectorRegionRaise.Apply(room, RandomArea(random), (ArrowType)random.Next((int)ArrowType.DiagonalNESW + 1), RandomSurface(random), RandomChange(random), smooth,
                oppositeDiagonalCorner: random.Next(2) == 0, autoSwitchDiagonals: random.Next(2) == 0, autoUpdateThroughPortal: false, grabbedFace: false, raiseConnectedHalves, static (_, _) => { });
        });
    }

    [TestMethod]
    public void TurningAndMirroring()
    {
        AssertStepsAreNotTurnedRound((room, random) =>
        {
            var transformation = new RectTransformation { QuadrantRotation = random.Next(4), MirrorX = random.Next(2) == 0 };
            RandomSector(room, random).Transform(transformation, random.Next(3) switch { 0 => null, 1 => true, _ => false });
        });
    }

    [TestMethod]
    public void Smoothing()
        => AssertStepsAreNotTurnedRound((room, random) => SurfaceHeightEdits.SmoothArea(room, RandomArea(random), RandomSurface(random), Step));

    [TestMethod]
    public void Flattening()
    {
        AssertStepsAreNotTurnedRound((room, random) =>
        {
            int? height = random.Next(3) == 0 ? null : random.Next(16) * Step;
            SurfaceHeightEdits.Flatten(room, RandomArea(random), height, ceiling: random.Next(2) == 0, includeWalls: random.Next(2) == 0);
        });
    }

    [TestMethod]
    public void Averaging()
        => AssertStepsAreNotTurnedRound((room, random) => SurfaceHeightEdits.Average(room, RandomArea(random), RandomSurface(random), Step));

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void RandomHeights(bool smooth)
    {
        AssertStepsAreNotTurnedRound((room, random) =>
        {
            if (smooth)
                SurfaceHeightEdits.SmoothRandom(room, RandomArea(random), random.Next(-4, 5), RandomSurface(random), random, Step);
            else
                SurfaceHeightEdits.SharpRandom(room, RandomArea(random), random.Next(-4, 5), RandomSurface(random), random, Step);
        });
    }

    [TestMethod]
    public void RealigningAndConvertingToQuads()
    {
        AssertStepsAreNotTurnedRound((room, random) =>
        {
            RandomSector(room, random).Floor.Offset(random.Next(Step));

            if (random.Next(2) == 0)
                SurfaceHeightEdits.RealignToStepHeight(room, RandomArea(random), RandomSurface(random), Step);
            else
                SurfaceHeightEdits.ConvertToQuads(room, RandomArea(random), RandomSurface(random), Step);
        });
    }

    [TestMethod]
    public void MovingTheCornersOfAShape()
    {
        AssertStepsAreNotTurnedRound((room, random) =>
            SectorRegionCorners.ModifyHeight(room, random.Next(1, RandomRooms.Size), random.Next(1, RandomRooms.Size), RandomSurface(random), RandomChange(random), RandomArea(random)));
    }

    [TestMethod]
    public void ChangingTheShapeOfTheSector()
    {
        AssertStepsAreNotTurnedRound((room, random) =>
        {
            RectangleInt2 area = RandomArea(random);
            bool ceiling = random.Next(2) == 0;

            switch (random.Next(5))
            {
                case 0:
                    SectorShapeEdits.FlipSplit(room, area, ceiling);
                    break;
                case 1:
                    SectorShapeEdits.SetDiagonalSplit(room, area, ceiling);
                    break;
                case 2:
                    SectorShapeEdits.SetDiagonalWall(room, area);
                    break;
                case 3:
                    SectorShapeEdits.SetWall(room, area);
                    break;
                default:
                    SectorShapeEdits.SetSurface(room, area, ceiling);
                    break;
            }
        }, flatStepsToo: false); // The wall of a diagonal wall may be past its open half, and it keeps its height when the wall becomes a step.
    }

    [TestMethod]
    public void AFlatStepHalfThatARandomToolPutsPastTheMainHalfMeetsItAtTheNearerEnd()
    {
        foreach (SectorVerticalPart surface in s_surfaces)
        {
            bool isFloor = surface == SectorVerticalPart.QA;
            int meeting = 0;

            for (int seed = 0; seed < 200; seed++)
            {
                Room room = new(Level.CreateSimpleLevel(), 3, 3, System.Numerics.Vector3.One);
                Sector sector = room.Sectors[1, 1];
                ref SectorSurface step = ref isFloor ? ref sector.Floor : ref sector.Ceiling;
                step.DiagonalSplit = DiagonalSplit.XpZn;
                step.XnZp += isFloor ? -Step : Step;

                SurfaceHeightEdits.SharpRandom(room, new RectangleInt2(1, 1, 1, 1), 3, surface, new Random(seed), Step);

                (int atLowXEnd, int atHighXEnd) = step.GetStepDepth(isFloor);
                Assert.IsTrue(atLowXEnd >= 0 || atHighXEnd >= 0, SectorText.Describe(sector));
                meeting += Math.Max(atLowXEnd, atHighXEnd) == 0 ? 1 : 0;
            }

            Assert.IsTrue(meeting > 0, "Some steps are moved back.");
        }
    }

    [TestMethod]
    public void DetachingAndJoining()
    {
        AssertStepsAreNotTurnedRound((room, random) =>
        {
            Sector sector = RandomSector(room, random);

            // The open half of a diagonal wall may lie past the wall, which is solid from the floor to the ceiling, and detaching keeps it there.
            if (sector.Type == SectorType.Wall)
                return;

            if (random.Next(2) == 0)
                DiagonalHalves.Detach(sector, RandomSurface(random), (SectorEdge)random.Next((int)SectorEdge.Count));
            else
                DiagonalHalves.Join(sector, RandomSurface(random));
        });
    }

    [TestMethod]
    public void Pasting()
    {
        var rooms = new RandomRooms(seed: 29, maxSplits: 2);
        Level level = Level.CreateSimpleLevel();

        AssertStepsAreNotTurnedRound((room, random) =>
        {
            Sector[,] copied = rooms.Create(Level.CreateSimpleLevel(), 0, 0).Sectors;
            var corner = new VectorInt2(random.Next(RandomRooms.Size - 1), random.Next(RandomRooms.Size - 1));

            if (SectorPaste.GetArea(room, corner, new VectorInt2(RandomRooms.Size, RandomRooms.Size)) is { } area)
                SectorPaste.Apply(level, room, area, within: null, copied);
        });
    }

    // Changes each room several times and looks at every sector after each change.
    private static void AssertStepsAreNotTurnedRound(Action<Room, Random> change, bool flatStepsToo = true)
    {
        var rooms = new RandomRooms(seed: 23, maxSplits: 2);
        var random = new Random(31);

        for (int count = 0; count < 100; count++)
        {
            Room room = rooms.Create(Level.CreateSimpleLevel(), 0, 0);

            for (int changes = 0; changes < 6; changes++)
            {
                string[] before = [.. room.Sectors.Cast<Sector>().Select(SectorText.Describe)];
                change(room, random);

                int index = 0;

                foreach (Sector sector in room.Sectors)
                {
                    bool holds = IsNotTurnedRound(sector, isFloor: true, flatStepsToo) && IsNotTurnedRound(sector, isFloor: false, flatStepsToo);
                    Assert.IsTrue(holds, $"The step is turned round.\nBefore: {before[index]}\nAfter: {SectorText.Describe(sector)}");
                    index++;
                }
            }
        }
    }

    private static bool IsNotTurnedRound(Sector sector, bool isFloor, bool flatStepsToo)
    {
        SectorSurface surface = isFloor ? sector.Floor : sector.Ceiling;

        if (surface.DiagonalSplit == DiagonalSplit.None || (!surface.StepHalfDetached && (sector.IsAnyWall || !flatStepsToo)))
            return true;

        (int atLowXEnd, int atHighXEnd) = surface.GetStepDepth(isFloor);
        return sector.IsAnyWall ? atLowXEnd >= 0 && atHighXEnd >= 0 : atLowXEnd >= 0 || atHighXEnd >= 0;
    }

    private static SectorVerticalPart RandomSurface(Random random)
        => s_surfaces[random.Next(s_surfaces.Length)];

    private static int RandomChange(Random random)
        => (random.Next(1, 6) * (random.Next(2) == 0 ? 1 : -1)) * Step;

    private static Sector RandomSector(Room room, Random random)
        => room.Sectors[random.Next(s_inside.X0, s_inside.X1 + 1), random.Next(s_inside.Y0, s_inside.Y1 + 1)];

    private static RectangleInt2 RandomArea(Random random)
    {
        int x = random.Next(s_inside.X0, s_inside.X1 + 1), z = random.Next(s_inside.Y0, s_inside.Y1 + 1);
        return new RectangleInt2(x, z, random.Next(x, s_inside.X1 + 1), random.Next(z, s_inside.Y1 + 1));
    }
}
