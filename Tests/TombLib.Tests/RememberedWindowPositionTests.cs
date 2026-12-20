using Nickelony.Toolkit.Windowing;
using TombLib.WPF;

namespace TombLib.Tests;

[TestClass]
public class RememberedWindowPositionTests
{
    // A primary monitor with a taskbar at the bottom and a second monitor of a higher resolution on its right.
    private static readonly WindowBounds Primary = new(0, 0, 1920, 1040);
    private static readonly WindowBounds Secondary = new(1920, 0, 2560, 1400);
    private static readonly WindowBounds[] WorkAreas = [Primary, Secondary];

    private static readonly WindowBounds OwnerOnPrimary = new(100, 100, 1600, 900);
    private static readonly WindowBounds OwnerOnSecondary = new(2000, 50, 2400, 1300);

    [TestMethod]
    public void AWindowRememberedOnTheMonitorOfItsOwner_OpensThere()
    {
        var remembered = new WindowBounds(2600, 400, 500, 300);

        Assert.AreEqual(remembered, RememberedWindowPosition.Plan(remembered, OwnerOnSecondary, WorkAreas));
    }

    [TestMethod]
    public void AWindowRememberedOnAnotherMonitorThanItsOwner_KeepsItsStartLocation()
    {
        // Another instance on the primary monitor closed the dialog there last.
        var remembered = new WindowBounds(600, 400, 500, 300);

        Assert.IsNull(RememberedWindowPosition.Plan(remembered, OwnerOnSecondary, WorkAreas));
    }

    [TestMethod]
    public void AWindowRememberedOffEveryMonitor_KeepsTheStartLocationOfItsOwner()
    {
        var remembered = new WindowBounds(-3000, 400, 500, 300);

        Assert.IsNull(RememberedWindowPosition.Plan(remembered, OwnerOnPrimary, WorkAreas));
    }

    [TestMethod]
    public void AWindowThatReachesUnderTheTaskbar_IsMovedOntoTheWorkAreaOfItsMonitor()
    {
        var remembered = new WindowBounds(1300, 900, 500, 300);

        Assert.AreEqual(new WindowBounds(1300, 740, 500, 300), RememberedWindowPosition.Plan(remembered, OwnerOnPrimary, WorkAreas));
    }

    [TestMethod]
    public void AWindowThatMostlyCoversTheSecondMonitor_IsMovedOntoIt()
    {
        var remembered = new WindowBounds(1800, 1200, 500, 300);

        Assert.AreEqual(new WindowBounds(1920, 1100, 500, 300), RememberedWindowPosition.Plan(remembered, OwnerOnSecondary, WorkAreas));
    }

    [TestMethod]
    public void AWindowWithoutOwnerOffEveryMonitor_IsMovedOntoTheNearestOne()
    {
        var remembered = new WindowBounds(5000, 200, 500, 300);

        Assert.AreEqual(new WindowBounds(3980, 200, 500, 300), RememberedWindowPosition.Plan(remembered, null, WorkAreas));
    }

    [TestMethod]
    public void AWindowLargerThanTheWorkArea_StartsAtItsTopLeftCorner()
    {
        var remembered = new WindowBounds(300, 200, 2500, 1200);

        Assert.AreEqual(new WindowBounds(0, 0, 2500, 1200), RememberedWindowPosition.Plan(remembered, OwnerOnPrimary, [Primary]));
    }

    [TestMethod]
    public void WithoutAKnownMonitor_TheWindowKeepsItsStartLocation()
        => Assert.IsNull(RememberedWindowPosition.Plan(new WindowBounds(100, 100, 500, 300), null, []));
}
