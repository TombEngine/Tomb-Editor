using TombLib.Workbench.StatusBars;

namespace TombLib.Workbench.Tests.StatusBars;

/// <summary>
/// What fits into a status bar and where it stands.
/// </summary>
[TestClass]
public sealed class StatusBarArrangementTests
{
    [TestMethod]
    [DataRow(300.0, 3, DisplayName = "All fit exactly, without the button")]
    [DataRow(299.0, 2, DisplayName = "One has to go, and the button fits in its place")]
    [DataRow(230.0, 2)]
    [DataRow(229.0, 1, DisplayName = "The button needs the room of one more")]
    [DataRow(130.0, 1)]
    [DataRow(129.0, 0)]
    [DataRow(30.0, 0)]
    [DataRow(0.0, 0, DisplayName = "No room at all")]
    [DataRow(299.7, 3, DisplayName = "The rounding of the layout moves nothing")]
    [DataRow(double.PositiveInfinity, 3)]
    public void TheItemsAtTheLeftGoBehindTheButton(double room, int shown)
        => Assert.AreEqual(shown, StatusBarArrangement.CountShown([100.0, 100.0, 100.0], 30.0, room));

    [TestMethod]
    public void AWideItemAtTheRightLeavesNoGap()
    {
        // The narrow one would fit, but it would then stand on the other side of the button.
        Assert.AreEqual(0, StatusBarArrangement.CountShown([20.0, 200.0], 30.0, 100.0));
        Assert.AreEqual(0, StatusBarArrangement.CountShown([], 30.0, 100.0));
        Assert.AreEqual(1, StatusBarArrangement.CountShown([20.0], 30.0, 25.0), "The button would be wider than the item that it stands for.");
    }

    [TestMethod]
    [DataRow(0.0, 1000.0, 450.0, DisplayName = "The middle is free")]
    [DataRow(450.0, 1000.0, 450.0)]
    [DataRow(500.0, 1000.0, 500.0, DisplayName = "It moves to the right of what is there")]
    [DataRow(0.0, 520.0, 420.0, DisplayName = "It moves to the left of what is there")]
    [DataRow(700.0, 800.0, 700.0, DisplayName = "It just fits")]
    [DataRow(700.0, 799.0, null)]
    [DataRow(700.0, 600.0, null)]
    public void TheTextStandsInTheMiddleOrAsNearAsItCan(double from, double to, double? expected)
        => Assert.AreEqual(expected, StatusBarArrangement.FindCenter(100.0, 1000.0, from, to));

    [TestMethod]
    public void AWidthGrowsAtOnce_AndShrinksOnlyWhenItIsReleased()
    {
        var width = new HeldWidth();

        Assert.AreEqual(50.0, width.Hold(50.0));
        Assert.IsFalse(width.IsHeld);
        Assert.AreEqual(50.0, width.Hold(40.0));
        Assert.AreEqual(60.0, width.Hold(60.0));
        Assert.AreEqual(60.0, width.Hold(45.0));
        Assert.IsTrue(width.IsHeld);

        width.Release();
        Assert.AreEqual(45.0, width.Width);
        Assert.IsFalse(width.IsHeld);
    }
}
