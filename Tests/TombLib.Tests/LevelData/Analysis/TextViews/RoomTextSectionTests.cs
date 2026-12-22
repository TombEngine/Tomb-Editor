using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.TextViews;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Tests.LevelData.Analysis.TextViews;

/// <summary>
/// The side section of a room (<see cref="RoomTextSection"/>): one column per sector and one row per click, slopes and diagonal steps read where the cut
/// crosses them, the letters of the openings, water, diagonal walls, the scale of a tall room and the cut of a long one.
/// </summary>
[TestClass]
public class RoomTextSectionTests
{
    [TestMethod]
    public void ACutAlongXShowsTheSlopeClickByClick_WestOnTheLeft()
    {
        (_, Room hall) = TextViewFixture.Build();

        RoomSectionView section = RoomTextSection.Render(hall, SectionAxis.X, 1);

        Assert.AreEqual(-1, section.Bottom);
        Assert.AreEqual(13, section.Top);
        Assert.AreEqual(1, section.ClicksPerRow);
        CollectionAssert.AreEqual(
            new[] { "y\\x  0 1 2 3 4 5 6", " 12  # # # # # # #", " 11  # . . . . # #" },
            section.Section.Rows.Take(3).ToArray());
        CollectionAssert.AreEqual(
            new[] { "  1  # . . / . # #", "  0  # . / # . # #", " -1  # # # # # # #" },
            section.Section.Rows.TakeLast(3).ToArray());
        StringAssert.Contains(section.Reading, "seen from the south");
    }

    [TestMethod]
    public void TheOpeningsShowTheirPortalLetters_BesideTheWallAndBelowTheFloor()
    {
        (_, Room hall) = TextViewFixture.Build();

        RoomSectionView section = RoomTextSection.Render(hall, SectionAxis.X, 3);

        Assert.AreEqual("  0  B . . . # . #", section.Section.Rows[^2]);
        Assert.AreEqual(" -1  # # A A # # #", section.Section.Rows[^1]);
        Assert.AreEqual(" 11  B . . . . . #", section.Section.Rows[2]);
        CollectionAssert.AreEqual(new[] { "A", "B" }, section.Portals.Select(static portal => portal.Letter).ToArray());
        CollectionAssert.IsSubsetOf(new[] { "A", "B" }, section.Section.Legend.Select(static entry => entry.Symbol).ToArray());
    }

    [TestMethod]
    public void ADiagonalStepIsReadWhereTheCutCrossesIt()
    {
        (_, Room hall) = TextViewFixture.Build();

        // The step at (4, 4) is high in its north-west half and low in its south-east half: a cut along Z through it rises toward the north.
        RoomSectionView section = RoomTextSection.Render(hall, SectionAxis.Z, 4);

        CollectionAssert.AreEqual(new[] { "  1  # . . # / #", "  0  # . . # / #" }, section.Section.Rows.Skip(section.Section.Rows.Count - 3).Take(2).ToArray());
        StringAssert.Contains(section.Reading, "seen from the east");
    }

    [TestMethod]
    public void ACutThroughTheMiddleOfADiagonalStepReadsTheStepWhereItCrossesTheDiagonal()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Step", 3, 3, ceiling: 2048);

        // A step at the corner of the higher X and lower Z, 4 clicks high and 0 on the diagonal, beside a flat triangle 3 clicks high. Both cuts cross the diagonal in the
        // middle of the sector, where the step reaches down to 0; read on the flat triangle there, the lowest row would be solid.
        room.FloorCorners(1, 1, xnZp: 768, xpZp: 0, xpZn: 1024, xnZn: 0, split: DiagonalSplit.XpZn);
        builder.Build();

        CollectionAssert.AreEqual(
            new[] { "  2  # \\ #", "  1  # \\ #", "  0  # \\ #", " -1  # # #" },
            RoomTextSection.Render(room.Room, SectionAxis.X, 1).Section.Rows.TakeLast(4).ToArray());
        CollectionAssert.AreEqual(
            new[] { "  2  # / #", "  1  # / #", "  0  # / #", " -1  # # #" },
            RoomTextSection.Render(room.Room, SectionAxis.Z, 1).Section.Rows.TakeLast(4).ToArray());
    }

    [TestMethod]
    public void AWaterRoomFillsItsOpenSpaceWithWater_AndADiagonalWallFillsHalf()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder pool = builder.AddRoom("Pool", 4, 3, ceiling: 512).DiagonalWall(2, 1, DiagonalSplit.XpZp);

        pool.Room.Properties.Type = RoomType.Water;
        builder.Build();

        RoomSectionView section = RoomTextSection.Render(pool.Room, SectionAxis.X, 1);

        CollectionAssert.AreEqual(new[] { "y\\x  0 1 2 3", "  2  # # # #", "  1  # ~ % #", "  0  # ~ % #", " -1  # # # #" }, section.Section.Rows.ToArray());
        CollectionAssert.AreEquivalent(new[] { "#", "~", "%" }, section.Section.Legend.Select(static entry => entry.Symbol).ToArray());
    }

    [TestMethod]
    public void ATallRoomGetsSeveralClicksPerRow_SoTheSectionStaysWithinItsRows()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        Room shaft = builder.AddRoom("Shaft", 3, 3, ceiling: 100 * 256).Room;

        builder.Build();

        RoomSectionView section = RoomTextSection.Render(shaft, SectionAxis.X, 1);

        Assert.AreEqual(2, section.ClicksPerRow);
        Assert.IsTrue(section.Section.Rows.Count - 1 <= RoomTextSection.MaxRows);
        Assert.AreEqual(-1, section.Bottom);
        Assert.IsTrue(section.Top >= 101);
        StringAssert.Contains(section.Reading, "one row per 2 clicks");
    }

    [TestMethod]
    public void ALongCutIsCut_AndTheSectionSaysSo()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        Room hall = builder.AddRoom("Long", 70, 3).Room;

        builder.Build();

        RoomSectionView whole = RoomTextSection.Render(hall, SectionAxis.X, 1);
        RoomSectionView rest = RoomTextSection.Render(hall, SectionAxis.X, 1, from: 64);

        Assert.AreEqual(0, whole.From);
        Assert.AreEqual(RoomTextSection.MaxLength - 1, whole.To);
        StringAssert.Contains(whole.Cut, "0 to 63");
        Assert.AreEqual(64, rest.From);
        Assert.AreEqual(69, rest.To);
        Assert.IsNull(rest.Cut);
    }

    [TestMethod]
    public void ACutOutsideTheRoomIsRefused()
    {
        (_, Room hall) = TextViewFixture.Build();

        Assert.ThrowsException<ArgumentOutOfRangeException>(() => RoomTextSection.Render(hall, SectionAxis.X, 6));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => RoomTextSection.Render(hall, SectionAxis.Z, 1, from: 2, to: 6));
    }

    [TestMethod]
    public void ACutThroughDetachedStepHalvesReadsTheirOwnHeights_AndNotesThemSectorBySector()
    {
        Room room = TextViewFixture.BuildDetachedHalves();

        RoomSectionView section = RoomTextSection.Render(room, SectionAxis.X, 1);

        // The step halves fall below their apex at 0, so the section reaches a click lower than for flat step halves.
        Assert.AreEqual(-2, section.Bottom);
        CollectionAssert.AreEqual(
            new[]
            {
                "x 1, z 1: floor step half: -1/0", "x 1, z 1: ceiling step half: 13/12",
                "x 2, z 1: floor step half: -1/0", "x 2, z 1: ceiling step half: 13/12",
                "x 3, z 1: floor step half: -1/0", "x 3, z 1: ceiling step half: 13/12",
                "x 4, z 1: floor step half: -1/0", "x 4, z 1: ceiling step half: 13/12"
            },
            section.Section.Notes?.ToArray());
        Assert.IsNull(RoomTextSection.Render(room, SectionAxis.X, 2).Section.Notes?.FirstOrDefault(static note => note.StartsWith("x 1,", StringComparison.Ordinal)),
            "The diagonal step that is not detached has no note.");
    }
}
