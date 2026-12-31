using TombEditor.Selection;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.Tests.Selection;

/// <summary>
/// The arrows that clicks inside the selection step through: a whole sector keeps the four edges and the four corners, and a diagonal half steps through the arrows that it has.
/// </summary>
[TestClass]
public sealed class SelectionArrowCycleTests
{
    [TestMethod]
    public void AWholeSectorStepsThroughItsFourEdgesOrFourCornersAndBackToTheWholeFace()
    {
        CollectionAssert.AreEqual(
            new[] { ArrowType.EdgeN, ArrowType.EdgeE, ArrowType.EdgeS, ArrowType.EdgeW, ArrowType.EntireFace },
            Cycle(SectorPart.Whole, corners: false));
        CollectionAssert.AreEqual(
            new[] { ArrowType.CornerNW, ArrowType.CornerNE, ArrowType.CornerSE, ArrowType.CornerSW, ArrowType.EntireFace },
            Cycle(SectorPart.Whole, corners: true));
    }

    [TestMethod]
    [DataRow(SectorEdge.XnZp, ArrowType.EdgeN, ArrowType.EdgeW, ArrowType.DiagonalNESW, ArrowType.CornerSE)]
    [DataRow(SectorEdge.XpZp, ArrowType.EdgeN, ArrowType.EdgeE, ArrowType.DiagonalNWSE, ArrowType.CornerSW)]
    [DataRow(SectorEdge.XpZn, ArrowType.EdgeE, ArrowType.EdgeS, ArrowType.DiagonalNESW, ArrowType.CornerNW)]
    [DataRow(SectorEdge.XnZn, ArrowType.EdgeS, ArrowType.EdgeW, ArrowType.DiagonalNWSE, ArrowType.CornerNE)]
    public void AHalfStepsThroughItsTwoEdgesAndItsDiagonal_OrItsThreeCorners(SectorEdge own, ArrowType firstEdge, ArrowType secondEdge, ArrowType diagonal, ArrowType missingCorner)
    {
        SectorPart half = SectorPart.Half(own, SectorVerticalPart.QA);

        CollectionAssert.AreEqual(new[] { firstEdge, secondEdge, diagonal, ArrowType.EntireFace }, Cycle(half, corners: false));

        ArrowType[] corners = [.. new[] { ArrowType.CornerNW, ArrowType.CornerNE, ArrowType.CornerSE, ArrowType.CornerSW }.Where(corner => corner != missingCorner), ArrowType.EntireFace];
        CollectionAssert.AreEqual(corners, Cycle(half, corners: true));
    }

    [TestMethod]
    public void AnArrowThatThePartDoesNotHaveStartsItsSequence()
    {
        SectorPart half = SectorPart.Half(SectorEdge.XnZp, SectorVerticalPart.QA);

        Assert.AreEqual(ArrowType.EdgeN, SelectionArrowCycle.Next(ArrowType.EdgeE, half, corners: false));
        Assert.AreEqual(ArrowType.CornerNW, SelectionArrowCycle.Next(ArrowType.EdgeN, half, corners: true));
        Assert.AreEqual(ArrowType.EdgeN, SelectionArrowCycle.Next(ArrowType.DiagonalNESW, SectorPart.Whole, corners: false));
    }

    // The arrows after each click from the whole face until the whole face comes back.
    private static ArrowType[] Cycle(SectorPart part, bool corners)
    {
        var arrows = new List<ArrowType>();
        ArrowType arrow = ArrowType.EntireFace;

        do
        {
            arrow = SelectionArrowCycle.Next(arrow, part, corners);
            arrows.Add(arrow);
        }
        while (arrow != ArrowType.EntireFace && arrows.Count < 10);

        return [.. arrows];
    }
}
