using System.Numerics;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// The diagonal halves of split sectors as the tools see them: the face that a click picks gives the half under the pointer, a raise of a half moves that half by the rules of the
/// diagonal step, texturing a half takes its triangle only, and everything that is not a half of the edited surface takes the whole sector.
/// </summary>
[TestClass]
public sealed class SectorHalfTests
{
    private const int X = 1;
    private const int Z = 1;

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];
    private static readonly SectorVerticalPart[] s_surfaces = [SectorVerticalPart.QA, SectorVerticalPart.WS];

    [TestMethod]
    public void TheTrianglePickedNearACornerOfAStepGivesTheHalfOfThatCorner()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            Room room = CreateRoom(split, isWall: false);
            Sector sector = room.Sectors[X, Z];

            foreach (SectorVerticalPart surface in s_surfaces)
            {
                foreach (SectorEdge corner in new[] { split.GetApex(), split.GetMainCorner() })
                {
                    SectorFace face = Pick(room, corner, surface);
                    string label = $"split {split}, {surface}, near {corner}";

                    Assert.IsTrue(surface == SectorVerticalPart.QA ? face.IsFloor() : face.IsCeiling(), $"{label}: picked {face}.");
                    Assert.AreEqual(SectorPart.Half(corner, surface), SectorHalf.FromFace(sector, face), label);
                }
            }
        }
    }

    [TestMethod]
    public void AFaceOfASurfaceWithoutASplitGivesTheWholeSector()
    {
        Room room = CreateRoom(DiagonalSplit.None, isWall: false);
        Sector sector = room.Sectors[X, Z];

        // A surface that is not flat is drawn as two triangles, but without a split it has no halves.
        foreach (SectorVerticalPart surface in s_surfaces)
        {
            foreach (SectorEdge corner in new[] { SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn })
                Assert.AreEqual(SectorPart.Whole, SectorHalf.FromFace(sector, Pick(room, corner, surface)), $"{surface} near {corner}");
        }

        Assert.AreEqual(SectorPart.Whole, SectorHalf.FromFace(sector, SectorFace.Wall_PositiveX_QA));
        Assert.AreEqual(SectorPart.Whole, SectorHalf.FromFace(sector, SectorFace.Wall_Diagonal_QA));
    }

    [TestMethod]
    public void TheDiagonalFacesOfADiagonalWallPickItsSolidHalfAndThoseOfAStepTheWholeSector()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            Sector wall = CreateRoom(split, isWall: true).Sectors[X, Z];
            SectorEdge solid = split.GetMainCorner();

            Assert.AreEqual(SectorPart.Half(solid, SectorVerticalPart.QA), SectorHalf.FromFace(wall, SectorFace.Wall_Diagonal_QA), $"{split}");
            Assert.AreEqual(SectorPart.Half(solid, SectorVerticalPart.QA), SectorHalf.FromFace(wall, SectorFace.Wall_Diagonal_Middle), $"{split}: the middle belongs to the floor");
            Assert.AreEqual(SectorPart.Half(solid, SectorVerticalPart.WS), SectorHalf.FromFace(wall, SectorFace.Wall_Diagonal_Ceiling2), $"{split}");

            // The open half of the wall has a floor and a ceiling of its own.
            Room wallRoom = CreateRoom(split, isWall: true);
            SectorEdge open = split.GetApex();
            Assert.AreEqual(SectorPart.Half(open, SectorVerticalPart.QA), SectorHalf.FromFace(wallRoom.Sectors[X, Z], Pick(wallRoom, open, SectorVerticalPart.QA)), $"{split}: the open half");

            Sector step = CreateRoom(split, isWall: false).Sectors[X, Z];
            Assert.AreEqual(SectorPart.Whole, SectorHalf.FromFace(step, SectorFace.Wall_Diagonal_QA), $"{split}: the riser of a step lies between its halves");
        }
    }

    [TestMethod]
    public void ARaiseOfTheWholeFaceMovesTheSelectedHalfAndTheOtherDiagonalKeyTheOtherHalf()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (SectorVerticalPart surface in s_surfaces)
            {
                foreach (SurfaceHalf half in new[] { SurfaceHalf.Step, SurfaceHalf.Main })
                {
                    foreach (bool otherDiagonalHalf in new[] { false, true })
                    {
                        Room room = CreateRoom(split, isWall: false);
                        Sector sector = room.Sectors[X, Z];
                        SectorPart part = SectorPart.Half(split.GetOwnCorner(half), surface);
                        string label = $"split {split}, {surface}, the {half} half, other diagonal key {otherDiagonalHalf}";

                        Assert.AreEqual(half, part.HalfOn(sector, surface), label);

                        bool diagonalStep = SectorHalf.RaisesDiagonalStep(sector, part, surface, otherDiagonalHalf);
                        SectorCorners moved = Raise(room, surface, diagonalStep);
                        SurfaceHalf movedHalf = otherDiagonalHalf ? (SurfaceHalf)(1 - (int)half) : half;

                        Assert.AreEqual(StoredCornersOf(split, movedHalf), moved, label);
                    }
                }
            }
        }
    }

    [TestMethod]
    public void ADragOfTheWholeFaceMovesTheSelectedHalfWhicheverTriangleItGrabbed_AndAWholeSectorTheGrabbedTriangle()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (SectorVerticalPart surface in s_surfaces)
            {
                foreach (SurfaceHalf grabbed in new[] { SurfaceHalf.Step, SurfaceHalf.Main })
                {
                    // The drag tool grabs a triangle and passes whether it is the level half, the diagonal step.
                    bool grabbedDiagonalStep = grabbed == SurfaceHalf.Step;

                    foreach (SurfaceHalf half in new[] { SurfaceHalf.Step, SurfaceHalf.Main })
                    {
                        Room room = CreateRoom(split, isWall: false);
                        SectorPart part = SectorPart.Half(split.GetOwnCorner(half), surface);
                        bool diagonalStep = SectorHalf.DragRaisesDiagonalStep(room.Sectors[X, Z], part, surface, grabbedDiagonalStep);

                        Assert.AreEqual(StoredCornersOf(split, half), Raise(room, surface, diagonalStep), $"split {split}, {surface}, the {half} half, grabbed on the {grabbed} triangle");
                    }

                    Room wholeRoom = CreateRoom(split, isWall: false);
                    bool wholeStep = SectorHalf.DragRaisesDiagonalStep(wholeRoom.Sectors[X, Z], SectorPart.Whole, surface, grabbedDiagonalStep);

                    Assert.AreEqual(StoredCornersOf(split, grabbed), Raise(wholeRoom, surface, wholeStep), $"split {split}, {surface}, the whole sector grabbed on the {grabbed} triangle");
                }
            }
        }
    }

    [TestMethod]
    public void ARaiseOfAnyOtherPartKeepsTheDiagonalKey()
    {
        Room room = CreateRoom(DiagonalSplit.XpZn, isWall: false);
        Sector sector = room.Sectors[X, Z];
        SectorPart floorHalf = SectorPart.Half(SectorEdge.XnZp, SectorVerticalPart.QA);

        foreach (bool key in new[] { false, true })
        {
            Assert.AreEqual(key, SectorHalf.RaisesDiagonalStep(sector, SectorPart.Whole, SectorVerticalPart.QA, key), "the whole sector");
            Assert.AreEqual(key, SectorHalf.RaisesDiagonalStep(sector, floorHalf, SectorVerticalPart.WS, key), "a half of the other surface");
            Assert.AreEqual(key, SectorHalf.RaisesDiagonalStep(sector, floorHalf, SectorVerticalPart.Floor2, key), "an extra split");
        }

        // A half whose split was removed, or turned by a quarter, is no half any more.
        sector.Floor.DiagonalSplit = DiagonalSplit.None;
        Assert.IsNull(floorHalf.HalfOn(sector, SectorVerticalPart.QA));
        sector.Floor.DiagonalSplit = DiagonalSplit.XpZp;
        Assert.IsNull(floorHalf.HalfOn(sector, SectorVerticalPart.QA));
    }

    [TestMethod]
    public void TexturingAHalfTakesItsTriangleOnly()
    {
        SectorFace[] floorFaces = [SectorFace.Floor, SectorFace.Floor_Triangle2];
        SectorFace[] ceilingFaces = [SectorFace.Ceiling, SectorFace.Ceiling_Triangle2];

        foreach (DiagonalSplit split in s_splits)
        {
            Sector sector = CreateRoom(split, isWall: false).Sectors[X, Z];

            foreach (SectorVerticalPart surface in s_surfaces)
            {
                SectorFace[] faces = surface == SectorVerticalPart.QA ? floorFaces : ceilingFaces;
                SectorFace[] otherFaces = surface == SectorVerticalPart.QA ? ceilingFaces : floorFaces;

                foreach (SurfaceHalf half in new[] { SurfaceHalf.Step, SurfaceHalf.Main })
                {
                    SectorPart part = SectorPart.Half(split.GetOwnCorner(half), surface);
                    SectorFace[] textured = [.. faces.Where(face => SectorHalf.TexturesFace(sector, part, face))];

                    CollectionAssert.AreEqual(new[] { faces.Single(face => split.GetHalfOf(face) == half) }, textured, $"split {split}, {surface}, the {half} half");
                    Assert.IsTrue(otherFaces.All(face => SectorHalf.TexturesFace(sector, part, face)), "The other surface is textured whole.");
                }

                Assert.IsTrue(faces.All(face => SectorHalf.TexturesFace(sector, SectorPart.Whole, face)));
            }
        }
    }

    // A room with one sector at (1, 1) whose floor and ceiling are a diagonal step (the level half one click off the sloped half) or a diagonal wall; without a split the sector is
    // not flat, so it is drawn as two triangles.
    private static Room CreateRoom(DiagonalSplit split, bool isWall)
    {
        var room = new Room(Level.CreateSimpleLevel(), 4, 4, Vector3.One);
        Sector sector = room.Sectors[X, Z];
        sector.Type = isWall ? SectorType.Wall : SectorType.Floor;
        sector.Floor.DiagonalSplit = split;
        sector.Ceiling.DiagonalSplit = split;

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
        {
            sector.Floor.SetHeight(corner, 1024 + 128 * (int)corner);
            sector.Ceiling.SetHeight(corner, 3072 - 128 * (int)corner);
        }

        if (split != DiagonalSplit.None)
        {
            SectorEdge flat = split.GetApex();
            sector.Floor.SetHeight(flat, 256);
            sector.Ceiling.SetHeight(flat, 3840);
        }

        room.BuildGeometry();
        return room;
    }

    // The face that a vertical ray picks a little inside a corner of the sector: down onto the floor, up onto the ceiling.
    private static SectorFace Pick(Room room, SectorEdge corner, SectorVerticalPart surface)
    {
        float east = corner is SectorEdge.XpZp or SectorEdge.XpZn ? 0.8f : 0.2f;
        float north = corner is SectorEdge.XnZp or SectorEdge.XpZp ? 0.8f : 0.2f;
        bool down = surface == SectorVerticalPart.QA;
        var origin = new Vector3((X + east) * Level.SectorSizeUnit, down ? 100000.0f : -100000.0f, (Z + north) * Level.SectorSizeUnit);
        RoomPicker.IntersectionInfo? hit = room.RoomPicker.RayIntersectsGeometry(new Ray(origin, down ? -Vector3.UnitY : Vector3.UnitY));

        Assert.IsNotNull(hit, $"Nothing is hit near {corner} of the {surface}.");
        Assert.IsTrue(hit.Value.Face.TryGetSector(out SectorFaceIdentity face));
        Assert.AreEqual(new VectorInt2(X, Z), face.Position);
        return face.Face;
    }

    // The stored corners that a raise of the whole face of a half changes while the step half is not detached: the apex for the step half, the other three for the main half.
    private static SectorCorners StoredCornersOf(DiagonalSplit split, SurfaceHalf half)
        => half == SurfaceHalf.Step ? split.GetApex().ToCorners() : SectorCorners.All & ~split.GetApex().ToCorners();

    private static SectorCorners Raise(Room room, SectorVerticalPart surface, bool diagonalStep)
    {
        Sector sector = room.Sectors[X, Z];
        int[] before = [.. Enumerable.Range(0, 4).Select(corner => sector.GetHeight(surface, (SectorEdge)corner))];

        SectorHeights.RaiseStepWise(room, X, Z, surface, diagonalStep, 128);

        SectorCorners moved = SectorCorners.None;

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
        {
            if (sector.GetHeight(surface, corner) != before[(int)corner])
                moved |= corner.ToCorners();
        }

        return moved;
    }
}
