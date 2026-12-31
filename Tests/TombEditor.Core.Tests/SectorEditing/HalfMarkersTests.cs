using System.Numerics;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// The points that the 3D view marks on split sectors while an arrow other than the whole face is selected: each is a corner that a key moves, at the height of the half that the key
/// moves there.
/// </summary>
[TestClass]
public sealed class HalfMarkersTests
{
    private const int X = 1;
    private const int Z = 1;

    [TestMethod]
    public void ADiagonalCornerShowsAPointForEachKeyAtTheHeightOfItsHalf_AndACornerOfOneHalfOnlyItsKey()
    {
        Room room = CreateRoom(DiagonalSplit.XnZp);
        Sector sector = room.Sectors[X, Z];
        sector.Floor.SetStepDiagonal(64, 128);
        var region = new SectorRegion(new RectangleInt2(X, Z, X, Z));

        HalfMarker[] floor = [.. HalfMarkers.Of(room, region, ArrowType.CornerNE).Where(marker => marker.Surface == SectorVerticalPart.QA)];

        CollectionAssert.AreEquivalent(new[]
        {
            new HalfMarker(X, Z, SectorVerticalPart.QA, SectorEdge.XpZp, SurfaceHalf.Main, sector.Floor.XpZp, HalfMarkerKeys.Raise),
            new HalfMarker(X, Z, SectorVerticalPart.QA, SectorEdge.XpZp, SurfaceHalf.Step, sector.Floor.GetHeight(SectorEdge.XpZp, SurfaceHalf.Step), HalfMarkerKeys.OtherDiagonalHalf)
        }, floor);

        // The north-west corner is the main half's own: only the raise keys move it.
        HalfMarker[] ownCorner = [.. HalfMarkers.Of(room, region, ArrowType.CornerNW).Where(marker => marker.Surface == SectorVerticalPart.QA)];
        Assert.AreEqual(1, ownCorner.Length);
        Assert.AreEqual(HalfMarkerKeys.Raise, ownCorner[0].Keys);
    }

    [TestMethod]
    public void ASelectedStepHalfMovesWithTheRaiseKeys_AndOnlyItsSurfaceIsMarked()
    {
        Room room = CreateRoom(DiagonalSplit.XnZp);
        SectorRegion region = new SectorRegion(new RectangleInt2(X, Z, X, Z)).WithPart(new VectorInt2(X, Z), SectorPart.Half(SectorEdge.XpZn, SectorVerticalPart.QA));

        HalfMarker[] markers = [.. HalfMarkers.Of(room, region, ArrowType.CornerSE)];

        Assert.AreEqual(1, markers.Length);
        Assert.AreEqual(SurfaceHalf.Step, markers[0].Half);
        Assert.AreEqual(HalfMarkerKeys.Raise, markers[0].Keys);
        Assert.AreEqual(SectorVerticalPart.QA, markers[0].Surface);
    }

    [TestMethod]
    public void TheWholeFace_ASurfaceWithNoSplit_AndTheSolidHalfOfADiagonalWallAreNotMarked()
    {
        var region = new SectorRegion(new RectangleInt2(X, Z, X, Z));

        Assert.AreEqual(0, HalfMarkers.Of(CreateRoom(DiagonalSplit.XnZp), region, ArrowType.EntireFace).Count());
        Assert.AreEqual(0, HalfMarkers.Of(CreateRoom(DiagonalSplit.None), region, ArrowType.EdgeN).Count());

        Room wallRoom = CreateRoom(DiagonalSplit.XnZp);
        wallRoom.Sectors[X, Z].Type = SectorType.Wall;
        Assert.IsTrue(HalfMarkers.Of(wallRoom, region, ArrowType.EdgeN).All(marker => marker.Half == SurfaceHalf.Step));
    }

    private static Room CreateRoom(DiagonalSplit split)
    {
        var room = new Room(Level.CreateSimpleLevel(), 4, 4, Vector3.One);
        Sector sector = room.Sectors[X, Z];
        sector.Type = SectorType.Floor;
        sector.Floor.DiagonalSplit = split;
        sector.Ceiling.DiagonalSplit = split;
        sector.Floor.XpZp = 512;
        sector.Floor.XnZn = 768;
        return room;
    }
}
