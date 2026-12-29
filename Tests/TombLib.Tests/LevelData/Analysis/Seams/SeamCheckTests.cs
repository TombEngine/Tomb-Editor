using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Seams;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Analysis.Seams;

/// <summary>
/// The T-junctions of the room geometry: a raised floor beside a wall splits the edges of the walls next to it, a subdivision at the height closes the junction, a
/// room sees the corners of the room beyond a portal but not of a room it only overlaps, and invisible faces and hidden rooms are left out as the compilers leave them out.
/// </summary>
[TestClass]
public class SeamCheckTests
{
    // The open row of a corridor of 12 by 3 sectors: the border walls are rows 0 and 2.
    private const int Row = 1;

    [TestMethod]
    public void AFlatRoomHasNoJunction()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Flat", 6, 6);

        builder.Build();

        Assert.AreEqual(0, SeamCheck.Check(room.Room).Count);
    }

    [TestMethod]
    public void ARaisedFloorSplitsTheEdgesOfTheWallsBesideIt_AtTheHeightOfTheStep()
    {
        Room corridor = Corridor(shape: null);

        IReadOnlyList<SeamFinding> findings = SeamCheck.Check(corridor);
        SeamFinding south = findings.Single(finding => finding.Sector == new VectorInt2(2, 0));

        // Sector (3, 1) is two clicks up: the walls of the border rows run from 0 to 12 clicks past both of its sides, and its step and the walls above it end at 2 clicks.
        CollectionAssert.AreEquivalent(new[] { new VectorInt2(2, 0), new VectorInt2(2, 2), new VectorInt2(4, 0), new VectorInt2(4, 2) }, findings.Select(finding => finding.Sector).ToArray());
        Assert.AreEqual(SectorFace.Wall_PositiveZ_Middle, south.Face);
        Assert.AreEqual(SectorEdge.XpZp, south.Corner, "The edge stands on the corner shared with the raised sector.");
        Assert.AreEqual((0, 3072), (south.Bottom, south.Top));
        CollectionAssert.AreEqual(new[] { 512 }, south.Heights.ToArray());
        CollectionAssert.Contains(south.Meeting.ToArray(), new SeamFace(corridor, new VectorInt2(3, Row), SectorFace.Wall_NegativeX_QA), "The step of the raised sector meets the edge.");
        Assert.IsTrue(south.Meeting.All(face => face.Face.IsWall()), "Only the walls that end at the junction are listed, not the floor that touches it at a point.");
        Assert.IsFalse(south.IsAcrossPortal);
        StringAssert.Contains(south.Message.ToString(), "north wall of sector (2, 0)");
        StringAssert.Contains(south.Message.ToString(), "2 clicks");
        StringAssert.Contains(south.Message.ToString(), "north-east corner");
        StringAssert.Contains(south.SuggestedFix.ToString(), "sector (3, 1)");
    }

    [TestMethod]
    public void GivingTheWallACornerAtTheHeight_ClosesTheJunction()
    {
        // The floor of the border sector (2, 0) rises to the step at its corner, so its wall gets a floor part up to 2 clicks and the rest above it.
        Room corridor = Corridor(shape => shape.FloorCorners(2, 0, xnZp: 0, xpZp: 512, xpZn: 0, xnZn: 0));

        IReadOnlyList<SeamFinding> findings = SeamCheck.Check(corridor);

        Assert.IsFalse(findings.Any(finding => finding.Sector == new VectorInt2(2, 0)));
        Assert.AreEqual(3, findings.Count, "The other three walls beside the step still have their junctions.");
    }

    [TestMethod]
    public void AJunctionInTheStepOfAFloor_SuggestsAFloorSubdivision()
    {
        // Two rows: sector (3, 1) is two clicks up and sector (3, 2) one click, so the step of (3, 1) toward the west runs from 0 to 2 clicks past the corner where
        // the step of (3, 2) ends at 1 click.
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Steps", 12, 4);

        room.Floor(new RectangleInt2(3, 1, 3, 1), 512).Floor(new RectangleInt2(3, 2, 3, 2), 256);
        builder.Build();

        SeamFinding step = SeamCheck.Check(room.Room).Single(finding => finding.Sector == new VectorInt2(3, 1) && finding.Face == SectorFace.Wall_NegativeX_QA);

        Assert.AreEqual(SectorEdge.XnZp, step.Corner);
        CollectionAssert.AreEqual(new[] { 256 }, step.Heights.ToArray());
        StringAssert.Contains(step.SuggestedFix.ToString(), "floor subdivision");
        StringAssert.Contains(step.SuggestedFix.ToString(), "north-west corner at 1 click,", "The fix names the corner.");
    }

    [TestMethod]
    public void TheCornersOfARoomBeyondAPortalCount_AndThoseOfARoomThatOnlyOverlapsDoNot()
    {
        (Room west, _) = TwoRooms(withPortal: true);
        (Room alone, _) = TwoRooms(withPortal: false);

        SeamFinding acrossPortal = SeamCheck.Check(west).Single(finding => finding.Sector == new VectorInt2(6, 0));

        Assert.IsTrue(acrossPortal.IsAcrossPortal);
        Assert.AreEqual(SectorEdge.XpZp, acrossPortal.Corner, "The edge stands on the plane of the portal.");
        CollectionAssert.AreEqual(new[] { 256 }, acrossPortal.Heights.ToArray());
        Assert.AreEqual(0, SeamCheck.Check(alone).Count, "Without the portal the east room is not a neighbour, though it overlaps the border of the west room.");
    }

    [TestMethod]
    public void AFaceTexturedInvisible_AndAHiddenRoom_AreLeftOut()
    {
        Room corridor = Corridor(shape => shape.Room.Sectors[2, 0].SetFaceTexture(SectorFace.Wall_PositiveZ_Middle, new TextureArea { Texture = TextureInvisible.Instance }));

        Assert.IsFalse(SeamCheck.Check(corridor).Any(finding => finding.Sector == new VectorInt2(2, 0)), "The compilers do not write an invisible face.");

        corridor.Properties.Hidden = true;

        Assert.AreEqual(0, SeamCheck.Check(corridor).Count);
    }

    [TestMethod]
    public void TheCacheKeepsTheFindingsUntilTheGeometryOfTheRoomOrOfANeighbourChanges()
    {
        (Room west, Room east) = TwoRooms(withPortal: true);
        var cache = new SeamCache();

        IReadOnlyList<SeamFinding> first = cache.Get(west);

        Assert.AreSame(first, cache.Get(west), "Unchanged geometry is not checked again.");
        Assert.IsTrue(cache.FacesOf(west).SetEquals(first.Select(static finding => new SectorFaceIdentity(finding.Sector.X, finding.Sector.Y, finding.Face))), "Only the faces whose edge is split are marked, not those that meet it.");

        // Flatten the raised column of the east room: the junctions on the plane of the portal go away.
        foreach (Sector sector in Enumerable.Range(1, 3).Select(z => east.Sectors[1, z]))
            sector.Floor.XnZp = sector.Floor.XpZp = sector.Floor.XpZn = sector.Floor.XnZn = 0;

        Assert.AreSame(first, cache.Get(west), "The cache follows the geometry, which is not rebuilt yet.");

        east.BuildGeometry();

        Assert.AreNotSame(first, cache.Get(west), "The rebuilt geometry of the neighbour makes the west room be checked again.");

        // The border sectors of the portal take their heights from the east room, so the editor rebuilds both rooms.
        west.BuildGeometry();

        Assert.AreEqual(0, cache.Get(west).Count);
        Assert.AreEqual(0, cache.FacesOf(east).Count);
    }

    // A corridor along X whose sector (3, 1) is two clicks up, shaped further before its geometry is built.
    private static Room Corridor(Action<RoomBuilder>? shape)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder corridor = builder.AddRoom("Corridor", 12, 3);

        corridor.Floor(new RectangleInt2(3, Row, 3, Row), 512);
        shape?.Invoke(corridor);
        builder.Build();

        return corridor.Room;
    }

    // Two rooms of 8 by 5 sectors that overlap by two columns on X; the first open column of the east room is one click up.
    private static (Room West, Room East) TwoRooms(bool withPortal)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder west = builder.AddRoom("West", 8, 5);
        RoomBuilder east = builder.AddRoom("East", 8, 5, new VectorInt3(6, 0, 0));

        east.Floor(new RectangleInt2(1, 1, 1, 3), 256);

        if (withPortal)
            west.Portal(new RectangleInt2(7, 1, 7, 3), PortalDirection.WallPositiveX, east.Room);

        builder.Build();
        return (west.Room, east.Room);
    }
}
