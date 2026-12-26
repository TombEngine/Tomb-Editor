using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.Tests;

/// <summary>
/// The selected sectors: a rectangle between the two corners of a drag, or a shape set through the region; the equality that decides whether a change is announced; and the clamp of a
/// selection to a room.
/// </summary>
[TestClass]
public sealed class SectorSelectionTests
{
    // The ring of 3 by 3 around (2, 2): every sector of (1, 1)-(3, 3) but the middle one.
    private static readonly SectorRegion s_ring = new SectorRegion(new RectangleInt2(1, 1, 3, 3)).Without(new VectorInt2(2, 2));

    private static SectorSelection Ring(ArrowType arrow = ArrowType.EntireFace)
        => new() { Region = s_ring, Arrow = arrow };

    [TestMethod]
    public void ADragSelectsTheRectangleBetweenItsCorners_InWhicheverDirectionItWent()
    {
        var selection = new SectorSelection { Start = new VectorInt2(5, 1), End = new VectorInt2(2, 3) };

        Assert.AreEqual(new RectangleInt2(2, 1, 5, 3), selection.Bounds);
        Assert.IsTrue(selection.Region.IsWholeRectangle);
        Assert.AreEqual(selection.Bounds, selection.Region.Bounds);
        Assert.AreEqual(new RectangleInt2(-1, -1, -1, -1), SectorSelection.None.Bounds);
    }

    [TestMethod]
    public void AShapeKeepsItsSectors_AndPutsTheCornersOnItsBounds()
    {
        SectorSelection selection = Ring(ArrowType.EdgeN);

        Assert.AreEqual(s_ring, selection.Region);
        Assert.AreEqual(new RectangleInt2(1, 1, 3, 3), selection.Bounds);
        Assert.AreEqual(new VectorInt2(1, 1), selection.Start);
        Assert.AreEqual(new VectorInt2(3, 3), selection.End);
        Assert.IsTrue(selection.Valid);
        Assert.IsFalse(selection.Region.Contains(2, 2));
        Assert.AreEqual(s_ring, selection.ChangeArrows(ArrowType.CornerNE).Region, "Changing the arrow keeps the shape.");
    }

    [TestMethod]
    public void ARegionThatIsAWholeRectangleIsAPlainSelection()
    {
        var fromRegion = new SectorSelection { Region = new RectangleInt2(1, 2, 3, 4) };
        var fromCorners = new SectorSelection { Start = new VectorInt2(1, 2), End = new VectorInt2(3, 4) };

        Assert.AreEqual(fromCorners, fromRegion);
        Assert.AreEqual(fromCorners.GetHashCode(), fromRegion.GetHashCode());
    }

    [TestMethod]
    public void AnEmptyRegionSelectsNothing()
    {
        var selection = new SectorSelection { Region = s_ring.Except(s_ring.Bounds) };

        Assert.AreEqual(SectorSelection.None, selection);
        Assert.IsTrue(selection.Empty);
        Assert.AreEqual(SectorSelection.None.Bounds, selection.Bounds);
    }

    [TestMethod]
    public void SettingACornerMakesTheSelectionTheRectangleBetweenTheCornersAgain()
    {
        SectorSelection selection = Ring();

        selection.End = new VectorInt2(4, 3);

        Assert.IsTrue(selection.Region.IsWholeRectangle);
        Assert.AreEqual(new RectangleInt2(1, 1, 4, 3), selection.Bounds);
    }

    [TestMethod]
    public void SelectionsAreEqualOnlyWithTheSameSectors_SoAChangedShapeInTheSameBoundsIsAnnounced()
    {
        SectorSelection ring = Ring();
        SectorSelection sameRing = new() { Region = new SectorRegion(new RectangleInt2(1, 1, 3, 3)).Except(new RectangleInt2(2, 2, 2, 2)) };
        SectorSelection otherShape = new() { Region = s_ring.With(new VectorInt2(2, 2)).Without(new VectorInt2(1, 2)) };
        var bounds = new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(3, 3) };

        Assert.AreEqual(ring, sameRing);
        Assert.IsTrue(ring == sameRing);
        Assert.AreEqual(ring.GetHashCode(), sameRing.GetHashCode());
        Assert.AreNotEqual(ring, otherShape, "The same bounds with other sectors.");
        Assert.IsTrue(ring != bounds, "A shape is not the rectangle of its bounds.");
        Assert.AreNotEqual(ring, Ring(ArrowType.EdgeE), "The arrow is part of the selection.");
    }

    [TestMethod]
    public void AShapeClampedToARoomKeepsItsSectorsInsideTheRoom()
    {
        var room = new Room(Level.CreateSimpleLevel(), 5, 5, Vector3.One);

        // The ring touches the border walls on no side; a ring moved onto the border at X 0 loses its column there.
        Assert.AreEqual(Ring().Region, Ring().ClampToRoom(room, null)?.Region);

        var onTheBorder = new SectorSelection { Region = s_ring.Translate(new VectorInt2(-1, 0)) };
        SectorSelection? clamped = onTheBorder.ClampToRoom(room, null);

        Assert.IsNotNull(clamped);
        Assert.AreEqual(s_ring.Translate(new VectorInt2(-1, 0)).Intersect(new RectangleInt2(1, 1, 3, 3)), clamped.Value.Region);
        Assert.AreEqual(new RectangleInt2(1, 1, 2, 3), clamped.Value.Bounds);
    }

    [TestMethod]
    public void AShapeWhoseSectorsAreAllOnTheBorderClampsToNothing()
    {
        var room = new Room(Level.CreateSimpleLevel(), 5, 5, Vector3.One);

        // One sector on the west border wall and one on the east border wall: the bounds reach into the room, the sectors do not.
        var onTheBorder = new SectorSelection { Region = SectorRegion.FromRectangles([new RectangleInt2(0, 1, 0, 1), new RectangleInt2(4, 1, 4, 1)]) };

        Assert.IsNull(onTheBorder.ClampToRoom(room, null));
    }

    [TestMethod]
    public void AHalfOfOneSectorIsKeptAsTheSelection_AndDiffersFromTheWholeSector()
    {
        var sector = new VectorInt2(4, 4);
        SectorRegion half = new SectorRegion(new RectangleInt2(sector, sector)).WithPart(sector, SectorPart.Half(SectorEdge.XpZn, SectorVerticalPart.WS));
        var selection = new SectorSelection { Region = half };
        var whole = new SectorSelection { Start = sector, End = sector };

        Assert.AreEqual(half, selection.Region);
        Assert.AreEqual(whole.Bounds, selection.Bounds);
        Assert.AreNotEqual(whole, selection);
        Assert.AreEqual(whole, new SectorSelection { Region = half.Widened() });
    }
}
