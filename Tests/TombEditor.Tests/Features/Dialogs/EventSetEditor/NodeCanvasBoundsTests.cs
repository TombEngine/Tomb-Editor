using System.Numerics;
using TombEditor.Features.Dialogs.EventSetEditor;

namespace TombEditor.Tests.Features.Dialogs.EventSetEditor;

[TestClass]
public class NodeCanvasBoundsTests
{
    [TestMethod]
    public void ANodeOnTheCanvasStaysWhereItIs()
        => Assert.AreEqual(new Vector2(100.0f, 120.0f), NodeCanvasBounds.Clamp(new Vector2(100.0f, 120.0f), 50.0, 8.0, 256));

    [TestMethod]
    public void ANodeAtTheRightEdgeIsMovedInUntilItsWholeWidthIsOnTheCanvas()
        => Assert.AreEqual(new Vector2(206.0f, 120.0f), NodeCanvasBounds.Clamp(new Vector2(256.0f, 120.0f), 50.0, 8.0, 256));

    [TestMethod]
    public void ANodeAtTheBottomEdgeIsMovedUpUntilItsWholeHeightIsOnTheCanvas()
        => Assert.AreEqual(new Vector2(100.0f, 8.0f), NodeCanvasBounds.Clamp(new Vector2(100.0f, 0.0f), 50.0, 8.0, 256));

    [TestMethod]
    public void ANodeStoredForALargerCanvasIsMovedOntoASmallerOne()
        => Assert.AreEqual(new Vector2(78.0f, 128.0f), NodeCanvasBounds.Clamp(new Vector2(250.0f, 250.0f), 50.0, 8.0, 128));

    [TestMethod]
    public void ANodePastTheTopOrLeftEdgeIsMovedIn()
        => Assert.AreEqual(new Vector2(0.0f, 256.0f), NodeCanvasBounds.Clamp(new Vector2(-10.0f, 300.0f), 50.0, 8.0, 256));

    [TestMethod]
    public void ANodeLargerThanTheCanvasKeepsItsTopLeftCornerInTheCanvasCorner()
        => Assert.AreEqual(new Vector2(0.0f, 16.0f), NodeCanvasBounds.Clamp(new Vector2(5.0f, 3.0f), 40.0, 30.0, 16));

    [TestMethod]
    public void ANodeWithoutAFinitePositionIsShownAtTheTopLeft()
        => Assert.AreEqual(new Vector2(0.0f, 256.0f), NodeCanvasBounds.Clamp(new Vector2(float.NaN, float.PositiveInfinity), 50.0, 8.0, 256));
}
