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

    // A primary monitor at 100 percent with a taskbar at the bottom, and a monitor at 125 percent on its left.
    private static readonly ScreenDescriptor PrimaryAt100 = new(new WindowBounds(0, 0, 1920, 1032), IsPrimary: true);
    private static readonly ScreenDescriptor LeftAt125 = new(new WindowBounds(-1920, 0, 1920, 1020));
    private static readonly ScreenDescriptor[] ScaledScreens = [PrimaryAt100, LeftAt125];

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

    [TestMethod]
    [DataRow(40, 190)]
    [DataRow(100, 250)]
    public void ADialogKeptOnAMonitorOfALowerScaleThanItsOwner_OpensAtTheRememberedOffset_WithItsSizeOnThatMonitor(int ownerMovedDown, int expectedTop)
    {
        // A dialog of 1000 by 700 at 100 percent is 1250 by 875 pixels at 125 percent, where it is made beside its owner.
        var owner = new WindowBounds(-1800, 60, 1500, 900);
        var closed = new WindowBounds(300, 150, 1000, 700);
        var remembered = RememberedWindowPosition.Remember(closed, owner);
        WindowBounds movedOwner = owner with { Y = owner.Y + ownerMovedDown };
        var madeAt125 = new WindowBounds(0, 0, 1250, 875);

        WindowFitPlan plan = OpenOnAnotherScale(remembered, madeAt125, movedOwner, 100.0 / 125.0);

        Assert.AreEqual(Array.IndexOf(ScaledScreens, PrimaryAt100), plan.ScreenIndex);
        Assert.AreEqual(new WindowBounds(300, expectedTop, 1000, 700), plan.Bounds, "The dialog keeps its offset from the owner, as it fits there with its size on that monitor.");
        Assert.AreEqual(1032 - 875, Fit(RememberedWindowPosition.Restore(remembered, madeAt125, movedOwner), ScaledScreens).Bounds.Y,
            "With its size at the scale of the owner the dialog would be pushed up, which is why it is fitted again.");
    }

    // As WindowConfiguration opens the window: at the remembered position, then fitted to the monitors by the toolkit.
    private static WindowFitPlan Open(System.Drawing.Point remembered, WindowBounds window, WindowBounds? owner)
        => Fit(RememberedWindowPosition.Restore(remembered, window, owner), Screens);

    // As WindowConfiguration opens a window that lands on a monitor of another scale: fitted with its size on the monitor where it was made, resized by the window system for the scale
    // of the monitor it lands on (its top-left corner stays), then fitted again from the remembered position with that size.
    private static WindowFitPlan OpenOnAnotherScale(System.Drawing.Point remembered, WindowBounds window, WindowBounds owner, double scaleRatio)
    {
        WindowBounds landed = Fit(RememberedWindowPosition.Restore(remembered, window, owner), ScaledScreens).Bounds;
        WindowBounds resized = landed with { Width = (int)Math.Round(landed.Width * scaleRatio), Height = (int)Math.Round(landed.Height * scaleRatio) };

        return Fit(RememberedWindowPosition.Restore(remembered, resized, owner), ScaledScreens);
    }

    private static WindowFitPlan Fit(WindowBounds bounds, IReadOnlyList<ScreenDescriptor> screens)
        => WindowFitPlanner.Plan(new WindowFitRequest { Bounds = bounds, Screens = screens });
}
