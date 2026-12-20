using Nickelony.Toolkit.Windowing;
using TombLib.WPF;

namespace TombLib.Tests;

[TestClass]
public class RememberedWindowPositionTests
{
    // A primary monitor with a taskbar at the bottom and a second monitor of a higher resolution on its right.
    private static readonly ScreenDescriptor Primary = new(new WindowBounds(0, 0, 1920, 1040), IsPrimary: true);
    private static readonly ScreenDescriptor Secondary = new(new WindowBounds(1920, 0, 2560, 1400));
    private static readonly ScreenDescriptor[] Screens = [Primary, Secondary];

    private static readonly WindowBounds OwnerOnPrimary = new(100, 100, 1600, 900);
    private static readonly WindowBounds OwnerOnSecondary = new(2000, 50, 2400, 1300);

    [TestMethod]
    public void ADialogClosedByAnInstanceOnOneMonitor_OpensBesideTheOwnerOfAnInstanceOnTheOtherMonitor()
    {
        var closed = new WindowBounds(600, 400, 500, 300);
        var remembered = RememberedWindowPosition.Remember(closed, OwnerOnPrimary);

        WindowFitPlan plan = Open(remembered, closed, OwnerOnSecondary);

        Assert.AreEqual(Array.IndexOf(Screens, Secondary), plan.ScreenIndex);
        Assert.AreEqual(new WindowBounds(2500, 350, 500, 300), plan.Bounds, "The dialog keeps its place beside its own owner.");
    }

    [TestMethod]
    public void ADialogKeptOnTheMonitorNextToItsOwner_OpensThereAgain()
    {
        var closed = new WindowBounds(2200, 300, 500, 300);
        var remembered = RememberedWindowPosition.Remember(closed, OwnerOnPrimary);

        WindowFitPlan plan = Open(remembered, closed, OwnerOnPrimary);

        Assert.AreEqual(Array.IndexOf(Screens, Secondary), plan.ScreenIndex);
        Assert.AreEqual(closed, plan.Bounds);
    }

    [TestMethod]
    public void AWindowWithoutOwner_OpensWhereItWasClosedOnTheDesktop()
    {
        var closed = new WindowBounds(2200, 300, 1200, 800);
        var remembered = RememberedWindowPosition.Remember(closed, null);

        Assert.AreEqual(closed, Open(remembered, closed, null).Bounds);
    }

    // As WindowConfiguration opens the window: at the remembered position, then fitted to the monitors by the toolkit.
    private static WindowFitPlan Open(System.Drawing.Point remembered, WindowBounds window, WindowBounds? owner)
        => WindowFitPlanner.Plan(new WindowFitRequest { Bounds = RememberedWindowPosition.Restore(remembered, window, owner), Screens = Screens });
}
