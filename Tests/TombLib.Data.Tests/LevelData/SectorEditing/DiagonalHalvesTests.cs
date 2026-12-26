using System.Numerics;
using TestSupport;
using TombLib.Data.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.SectorEditing;

/// <summary>
/// Detaching the diagonal halves of a floor or ceiling keeps every triangle of the room where it was drawn, with its texture, and joining them makes the step half flat at its apex again.
/// The drawn room is compared, not the stored corners, so a detach that kept the numbers but moved a triangle or a texture would fail.
/// </summary>
[TestClass]
public sealed class DiagonalHalvesTests
{
    private const int Click = 256;
    private const int Ceiling = 16 * Click;

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    [TestMethod]
    public void DetachingASurfaceWithNoSplitKeepsEveryTriangleAndItsTexture()
    {
        foreach (bool floor in new[] { true, false })
        {
            foreach (bool toggled in new[] { false, true })
            {
                foreach (SectorEdge? stepCorner in new SectorEdge?[] { null, SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn })
                {
                    string label = $"{(floor ? "floor" : "ceiling")}, split direction toggled {toggled}, step corner {stepCorner?.ToString() ?? "none"}";
                    Room room = BuildFoldedSector(floor, toggled);
                    Sector sector = room.Sectors[1, 1];
                    List<string> before = DrawnTriangles(room);

                    Assert.IsTrue(DiagonalHalves.Detach(sector, Surface(floor), stepCorner), label);
                    room.BuildGeometry();

                    SectorSurface surface = floor ? sector.Floor : sector.Ceiling;
                    Assert.AreNotEqual(DiagonalSplit.None, surface.DiagonalSplit, label);
                    Assert.IsTrue(surface.StepHalfDetached, label);
                    CollectionAssert.AreEquivalent(before, DrawnTriangles(room), $"{label}: the room is drawn as before.");
                }
            }
        }
    }

    [TestMethod]
    public void DetachingAFlatSurfaceKeepsItsShape()
    {
        foreach (bool floor in new[] { true, false })
        {
            var builder = new LevelBuilder(TRVersion.Game.TombEngine);
            RoomBuilder room = builder.AddRoom("Room", 3, 3, ceiling: Ceiling);
            builder.Build();
            int height = floor ? 0 : Ceiling;
            List<string> before = DrawnTriangles(room.Room, withTextures: false);

            Assert.IsTrue(DiagonalHalves.Detach(room.Room.Sectors[1, 1], Surface(floor), null));
            room.Room.BuildGeometry();

            // A flat sector is drawn as one face of two triangles along its own diagonal; once split, as its two halves, which cover the same square at the same height.
            List<string> after = DrawnTriangles(room.Room, withTextures: false);
            CollectionAssert.AreEquivalent(before.Where(triangle => !OnSurface(triangle, height)).ToList(), after.Where(triangle => !OnSurface(triangle, height)).ToList());
            Assert.AreEqual(2, after.Count(triangle => OnSurface(triangle, height)), floor ? "floor" : "ceiling");
        }
    }

    [TestMethod]
    public void TheStepHalfOfADetachedSurfaceIsTheTriangleAskedForOrByDefaultTheOneAwayFromTheRoom()
    {
        foreach (bool floor in new[] { true, false })
        {
            foreach (bool toggled in new[] { false, true })
            {
                Room room = BuildFoldedSector(floor, toggled);
                SectorSurface folded = floor ? room.Sectors[1, 1].Floor : room.Sectors[1, 1].Ceiling;
                (SectorEdge first, SectorEdge second) = folded.SplitDirectionIsXEqualsZ ? (SectorEdge.XnZp, SectorEdge.XpZn) : (SectorEdge.XpZp, SectorEdge.XnZn);

                // The default takes the triangle whose own corner lies lower on a floor and higher on a ceiling.
                int firstHeight = folded.GetHeight(first);
                int secondHeight = folded.GetHeight(second);
                SectorEdge expectedDefault = firstHeight == secondHeight || (firstHeight < secondHeight) == floor ? first : second;

                foreach ((SectorEdge? asked, SectorEdge expected) in new (SectorEdge?, SectorEdge)[] { (null, expectedDefault), (first, first), (second, second), (OnDiagonal(first), expectedDefault) })
                {
                    Room fresh = BuildFoldedSector(floor, toggled);
                    Sector sector = fresh.Sectors[1, 1];
                    DiagonalHalves.Detach(sector, Surface(floor), asked);

                    SectorSurface surface = floor ? sector.Floor : sector.Ceiling;
                    Assert.AreEqual(expected, surface.DiagonalSplit.GetApex(), $"{(floor ? "floor" : "ceiling")}, toggled {toggled}, asked {asked?.ToString() ?? "none"}");
                }
            }
        }
    }

    [TestMethod]
    public void DetachingASplitSurfaceKeepsItsSplitAndItsFlatStep_AndASecondDetachDoesNothing()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (bool floor in new[] { true, false })
            {
                Room room = BuildStep(split, floor);
                Sector sector = room.Sectors[1, 1];
                List<string> before = DrawnTriangles(room);

                Assert.IsTrue(DiagonalHalves.Detach(sector, Surface(floor), SectorEdge.XnZp));
                room.BuildGeometry();

                SectorSurface surface = floor ? sector.Floor : sector.Ceiling;
                int apex = surface.GetHeight(split.GetApex());
                Assert.AreEqual(split, surface.DiagonalSplit);
                Assert.AreEqual((apex, apex), surface.GetStepDiagonal());
                Assert.IsTrue(surface.StepHalfDetached);
                CollectionAssert.AreEquivalent(before, DrawnTriangles(room), $"{split}, {(floor ? "floor" : "ceiling")}");

                Assert.IsFalse(DiagonalHalves.CanDetach(sector, Surface(floor)), "The halves are detached already.");
                Assert.IsFalse(DiagonalHalves.Detach(sector, Surface(floor), null), "The halves are detached already.");
            }
        }
    }

    [TestMethod]
    public void JoiningMakesTheStepHalfFlatAtItsApexAgain()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (bool floor in new[] { true, false })
            {
                Room room = BuildStep(split, floor);
                Sector sector = room.Sectors[1, 1];
                ref SectorSurface surface = ref floor ? ref sector.Floor : ref sector.Ceiling;
                int apex = surface.GetHeight(split.GetApex());
                List<string> flat = DrawnTriangles(room);

                Assert.IsFalse(DiagonalHalves.CanJoin(sector, Surface(floor)), "A flat step has nothing to join.");
                Assert.IsFalse(DiagonalHalves.Join(sector, Surface(floor)), "A flat step has nothing to join.");

                surface.SetStepDiagonal(apex - Click, apex - 2 * Click);
                room.BuildGeometry();
                CollectionAssert.AreNotEquivalent(flat, DrawnTriangles(room), "The tilted step half is drawn apart from the flat one.");

                Assert.IsTrue(DiagonalHalves.CanJoin(sector, Surface(floor)));
                Assert.IsTrue(DiagonalHalves.Join(sector, Surface(floor)));
                room.BuildGeometry();

                Assert.IsFalse(surface.StepHalfDetached);
                Assert.AreEqual(split, surface.DiagonalSplit);
                CollectionAssert.AreEquivalent(flat, DrawnTriangles(room), $"{split}, {(floor ? "floor" : "ceiling")}: the flat step is back.");
            }
        }
    }

    [TestMethod]
    [DataRow(6, 6, 2)]
    [DataRow(10, 8, 1)]
    public void AJoinedStepHalfMayCrossTheMainHalfButIsNotPastItAtBothEnds(int apex, int expected, int walls)
    {
        // The step half rises from one click to its apex, and the main half has its corners on the diagonal at four and at eight.
        Room room = BuildStep(DiagonalSplit.XpZn, floor: true);
        Sector sector = room.Sectors[1, 1];
        sector.Floor = new SectorSurface { XnZp = apex * Click, XpZp = 4 * Click, XpZn = 8 * Click, XnZn = 8 * Click, DiagonalSplit = DiagonalSplit.XpZn };
        sector.Floor.SetStepDiagonal(Click, Click);

        Assert.IsTrue(DiagonalHalves.Join(sector, SectorVerticalPart.QA));
        room.BuildGeometry();

        Assert.AreEqual(expected * Click, sector.Floor.XnZp, "The flat step is no higher than the higher corner of the main half.");
        Assert.AreEqual(walls, RoomWalls.FacesOf(room, new VectorInt2(1, 1), Direction.Diagonal).Count, "The walls between the halves are drawn.");
        Assert.AreEqual(0, RoomWalls.FindFaults(room).Count, "Nothing is open around the step.");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AnEvenStepHalfThatCrossesTheMainHalfHasNothingToJoin(bool floor)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            // The main half slopes along the diagonal from two clicks before its other corners to two clicks past them, and the step half has its apex between them.
            Room room = BuildStep(split, floor);
            Sector sector = room.Sectors[1, 1];
            ref SectorSurface surface = ref floor ? ref sector.Floor : ref sector.Ceiling;
            (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = split.GetDiagonalCorners();
            int middle = 5 * Click;
            surface.SetHeight(split.GetMainCorner(), middle);
            surface.SetHeight(atLowXEnd, middle - (2 * Click));
            surface.SetHeight(atHighXEnd, middle + (2 * Click));
            surface.SetHeight(split.GetApex(), middle);
            surface.SetStepDiagonal(middle - Click, middle + Click);

            if (floor)
                sector.Ceiling.SetHeight(12 * Click);
            else
                sector.Floor.SetHeight(-4 * Click);

            Assert.IsTrue(DiagonalHalves.CanJoin(sector, Surface(floor)), "The tilted step half can be made even.");
            Assert.IsTrue(DiagonalHalves.Join(sector, Surface(floor)));
            Assert.AreEqual((middle, middle), surface.GetStepDiagonal());
            Assert.IsTrue(surface.HasReverseWall(floor), "The even step half still crosses the main half.");

            string joined = SectorText.Describe(sector);

            Assert.IsFalse(DiagonalHalves.CanJoin(sector, Surface(floor)), "The step half is even at its apex already.");
            Assert.IsFalse(DiagonalHalves.Join(sector, Surface(floor)));
            Assert.AreEqual(joined, SectorText.Describe(sector));
        }
    }

    [TestMethod]
    public void AWallOrABorderWallIsNotDetached()
    {
        foreach (SectorType type in new[] { SectorType.Wall, SectorType.BorderWall })
        {
            Room room = BuildFoldedSector(floor: true, toggled: false);
            Sector sector = room.Sectors[1, 1];
            sector.Type = type;

            Assert.IsFalse(DiagonalHalves.CanDetach(sector, SectorVerticalPart.QA), type.ToString());
            Assert.IsFalse(DiagonalHalves.Detach(sector, SectorVerticalPart.QA, null), type.ToString());
            Assert.AreEqual(DiagonalSplit.None, sector.Floor.DiagonalSplit, type.ToString());
        }
    }

    [TestMethod]
    public void APlainSurfaceUnderAPortalIsNotDetached_AndCanDetachSaysSoFromTheSectorItself()
    {
        // A ceiling portal over the middle sector of the lower room is a floor portal of the middle sector of the upper room.
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder lower = builder.AddRoom("Lower", 4, 3, ceiling: Ceiling);
        RoomBuilder upper = builder.AddRoom("Upper", 3, 3, new VectorInt3(0, Ceiling, 0), ceiling: Ceiling);
        lower.Portal(new RectangleInt2(1, 1, 1, 1), PortalDirection.Ceiling, upper.Room);
        builder.Build();

        foreach ((Sector sector, SectorVerticalPart surface, string what) in new[] { (lower.Room.Sectors[1, 1], SectorVerticalPart.WS, "ceiling"), (upper.Room.Sectors[1, 1], SectorVerticalPart.QA, "floor") })
        {
            Assert.IsFalse(DiagonalHalves.CanDetach(sector, surface), what);
            Assert.IsFalse(DiagonalHalves.Detach(sector, surface, null), what);
            Assert.AreEqual(DiagonalSplit.None, (surface == SectorVerticalPart.QA ? sector.Floor : sector.Ceiling).DiagonalSplit, what);
        }

        // The sector beside it in the lower room has no portal over its ceiling.
        Assert.IsTrue(DiagonalHalves.CanDetach(lower.Room.Sectors[2, 1], SectorVerticalPart.WS));
        Assert.IsTrue(DiagonalHalves.Detach(lower.Room.Sectors[2, 1], SectorVerticalPart.WS, null));
    }

    private static SectorVerticalPart Surface(bool floor)
        => floor ? SectorVerticalPart.QA : SectorVerticalPart.WS;

    // A corner on the diagonal of the triangles whose own corners are first and the one opposite it.
    private static SectorEdge OnDiagonal(SectorEdge first)
        => (SectorEdge)(((int)first + 1) % 4);

    // A 3x3 room whose middle sector has a floor or ceiling folded along one of its diagonals (not a plane), with a different texture on each of its two triangles.
    private static Room BuildFoldedSector(bool floor, bool toggled)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Room", 3, 3, ceiling: Ceiling);
        Sector sector = room.Room.Sectors[1, 1];

        if (floor)
            room.FloorCorners(1, 1, 0, Click, 3 * Click, Click, splitToggled: toggled);
        else
            room.CeilingCorners(1, 1, Ceiling, Ceiling - Click, Ceiling - 3 * Click, Ceiling - Click, splitToggled: toggled);

        sector.SetFaceTexture(floor ? SectorFace.Floor : SectorFace.Ceiling, TextureArea.Invisible);
        builder.Build();
        return room.Room;
    }

    // A 3x3 room whose middle sector has a diagonal step on its floor or ceiling, the step half a click away from the main half.
    private static Room BuildStep(DiagonalSplit split, bool floor)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Room", 3, 3, ceiling: Ceiling);
        int main = floor ? 0 : Ceiling;
        int apexHeight = floor ? -Click : Ceiling + Click;
        int[] heights = [main, main, main, main];
        heights[(int)split.GetApex()] = apexHeight;

        if (floor)
            room.FloorCorners(1, 1, heights[0], heights[1], heights[2], heights[3], split);
        else
            room.CeilingCorners(1, 1, heights[0], heights[1], heights[2], heights[3], split);

        builder.Build();
        return room.Room;
    }

    // Whether a drawn triangle lies in the square of the middle sector at one height.
    private static bool OnSurface(string triangle, int height)
    {
        string[] corners = triangle.Split('>', StringSplitOptions.RemoveEmptyEntries).Take(3).Select(corner => corner.Trim().TrimStart('<')).ToArray();
        return corners.All(corner => corner.Split(", ") is [var x, var y, var z] && x is "1024" or "2048" && z is "1024" or "2048" && y == height.ToString());
    }

    // Every triangle that the room draws, as its three corners in a fixed order and its texture, so two drawings compare whatever the order of their vertices and faces.
    private static List<string> DrawnTriangles(Room room, bool withTextures = true)
    {
        RoomGeometry geometry = room.RoomGeometry;
        var triangles = new List<string>();

        for (int triangle = 0; triangle < geometry.TriangleTextureAreas.Count; triangle++)
        {
            IEnumerable<Vector3> corners = geometry.VertexPositions.Skip(triangle * 3).Take(3).OrderBy(position => position.X).ThenBy(position => position.Z).ThenBy(position => position.Y);
            TextureArea texture = geometry.TriangleTextureAreas[triangle];
            string textureName = texture == TextureArea.Invisible ? "invisible" : texture == TextureArea.None ? "none" : "other";
            triangles.Add(withTextures ? string.Join(" ", corners) + " " + textureName : string.Join(" ", corners));
        }

        return triangles;
    }
}
