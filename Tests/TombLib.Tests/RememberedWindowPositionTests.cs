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
    private static readonly double[] ScaledScreenScales = [1.0, 1.25];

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

        WindowFitPlan plan = OpenOnAnotherScale(remembered, madeAt125, movedOwner);

        Assert.AreEqual(Array.IndexOf(ScaledScreens, PrimaryAt100), plan.ScreenIndex);
        Assert.AreEqual(new WindowBounds(300, expectedTop, 1000, 700), plan.Bounds, "The dialog keeps its offset from the owner, as it fits there with its size on that monitor.");
        Assert.AreEqual(1032 - 875, Fit(RememberedWindowPosition.Restore(remembered, madeAt125, movedOwner), ScaledScreens).Bounds.Y,
            "With its size at the scale of the owner the dialog would be pushed up, which is why Place fits it again.");
    }

    [TestMethod]
    [DataRow(true, DisplayName = "The scale changes with the move")]
    [DataRow(false, DisplayName = "The scale changes when the window is shown")]
    public void AMainWindowMadeOnAMonitorOfAHigherScale_OpensWithItsSizeOnTheMonitorItWasClosedOn(bool isScaledByTheMove)
    {
        // 1600 by 940 at 100 percent fits the primary monitor; the 2000 by 1175 pixels that the window has at 125 percent, where the pointer is at the start, do not.
        var closed = new WindowBounds(200, 40, 1600, 940);
        var remembered = RememberedWindowPosition.Remember(closed, null);
        var window = new ScaledWindow(new WindowBounds(-1900, 10, 2000, 1175), LeftAt125, isScaledByTheMove);

        Action fitAgain = RememberedWindowPosition.Place(remembered, null, () => window.Bounds, () => window.Scale, window.Fit);

        if (!isScaledByTheMove)
        {
            _ = window.TakeScaleOfItsMonitor();
            fitAgain();
        }

        Assert.AreEqual(closed, window.Bounds);
        Assert.AreEqual(1.0, window.Scale);
    }

    [TestMethod]
    public void AWindowThatStraddlesTwoMonitorsOfDifferentScales_IsFittedAgainOnce()
    {
        // 1250 pixels wide the window belongs to the primary monitor, and 1000 pixels wide, its size there, to the one on the left, which makes it 1250 pixels wide again.
        var remembered = new System.Drawing.Point(-600, 40);
        var window = new ScaledWindow(new WindowBounds(-1900, 10, 1250, 750), LeftAt125, isScaledByTheMove: false);
        Action fitAgain = RememberedWindowPosition.Place(remembered, null, () => window.Bounds, () => window.Scale, window.Fit);
        int changes = 0;

        // Every change of the scale fits the window again, as WindowConfiguration does until the window has its content.
        while (changes < 10 && window.TakeScaleOfItsMonitor())
        {
            changes++;
            fitAgain();
        }

        Assert.AreEqual(2, changes, "The window goes to the other monitor once, and does not move back and forth for ever.");
    }

    // As WindowConfiguration opens the window: at the remembered position, then fitted to the monitors by the toolkit.
    private static WindowFitPlan Open(System.Drawing.Point remembered, WindowBounds window, WindowBounds? owner)
        => Fit(RememberedWindowPosition.Restore(remembered, window, owner), Screens);

    // Places a window made at the scale of its owner with the code of WindowConfiguration, and answers where the window ends.
    private static WindowFitPlan OpenOnAnotherScale(System.Drawing.Point remembered, WindowBounds made, WindowBounds owner)
    {
        var window = new ScaledWindow(made, LeftAt125, isScaledByTheMove: true);

        _ = RememberedWindowPosition.Place(remembered, owner, () => window.Bounds, () => window.Scale, window.Fit);

        return new WindowFitPlan(window.Bounds, window.ScreenIndex, WasAdjusted: false);
    }

    private static WindowFitPlan Fit(WindowBounds bounds, IReadOnlyList<ScreenDescriptor> screens)
        => WindowFitPlanner.Plan(new WindowFitRequest { Bounds = bounds, Screens = screens });

    // A window that the window system resizes for the scale of the monitor a move lands it on (its top-left corner stays), with the move or when it is shown.
    private sealed class ScaledWindow(WindowBounds bounds, ScreenDescriptor madeOn, bool isScaledByTheMove)
    {
        public WindowBounds Bounds { get; private set; } = bounds;

        public int ScreenIndex { get; private set; } = Array.IndexOf(ScaledScreens, madeOn);

        public double Scale { get; private set; } = ScaledScreenScales[Array.IndexOf(ScaledScreens, madeOn)];

        public WindowFitPlan Fit(WindowBounds wanted)
        {
            WindowFitPlan plan = RememberedWindowPositionTests.Fit(wanted, ScaledScreens);

            Bounds = plan.Bounds;
            ScreenIndex = plan.ScreenIndex;

            if (isScaledByTheMove)
                _ = TakeScaleOfItsMonitor();

            return plan;
        }

        /// <summary>Gives the window the scale of the monitor it is on, and answers whether that is a new one.</summary>
        public bool TakeScaleOfItsMonitor()
        {
            double scale = ScaledScreenScales[ScreenIndex];

            if (scale == Scale)
                return false;

            Bounds = Bounds with { Width = (int)Math.Round(Bounds.Width * scale / Scale), Height = (int)Math.Round(Bounds.Height * scale / Scale) };
            Scale = scale;

            return true;
        }
    }
}
