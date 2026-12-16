using Nickelony.Toolkit.Windowing;
using TombIDE.Core.Settings;
using TombIDE.Core.Settings.LegacyImport;

namespace TombIDE.Core.Tests.Settings;

/// <summary>
/// Where the main window opens from the placement that it saved: onto a screen that exists now, with its size and maximized state kept, and the size in device-independent units, so that a
/// monitor of another scale cannot make it grow or shrink at each start.
/// </summary>
[TestClass]
public class WindowPlacementRulesTests
{
	private static readonly ScreenDescriptor s_primary = new(new WindowBounds(0, 0, 1920, 1040), IsPrimary: true);
	private static readonly ScreenDescriptor s_right = new(new WindowBounds(1920, 0, 2560, 1400), IsPrimary: false);
	private static readonly ScreenDescriptor s_left = new(new WindowBounds(-1280, -100, 1280, 1024), IsPrimary: false);

	private static WindowFitPlan? Resolve(WindowPlacement? saved, double scale = 1.0, params ScreenDescriptor[] screens)
		=> WindowPlacementRules.Resolve(saved, screens, scale, 1000.0, 500.0);

	private static bool IsInside(WindowBounds inner, WindowBounds area)
		=> inner.X >= area.X && inner.Y >= area.Y && inner.Right <= area.Right && inner.Bottom <= area.Bottom;

	[TestMethod]
	public void APlaceOnAScreenThatExists_IsUsedAsItWas()
	{
		WindowFitPlan? plan = Resolve(new WindowPlacement(100, 80, 1280.0, 800.0, false), 1.0, s_primary);

		Assert.AreEqual(new WindowBounds(100, 80, 1280, 800), plan?.Bounds);
	}

	[TestMethod]
	public void APlaceOnASecondScreen_IsKeptWhileThatScreenIsThere()
	{
		var saved = new WindowPlacement(2200, 100, 1280.0, 800.0, true);

		Assert.AreEqual(new WindowBounds(2200, 100, 1280, 800), Resolve(saved, 1.0, s_primary, s_right)?.Bounds);
	}

	[TestMethod]
	public void APlaceOnAScreenThatIsGone_KeepsItsSize_AndComesToTheNearestWorkArea()
	{
		var saved = new WindowPlacement(2200, 100, 1280.0, 800.0, true);

		WindowFitPlan? plan = Resolve(saved, 1.0, s_primary);

		Assert.IsNotNull(plan);
		Assert.IsTrue(IsInside(plan.Bounds, s_primary.WorkingArea), "The window is on the screen that is left.");
		Assert.AreEqual(1280, plan.Bounds.Width, "The size is kept.");
		Assert.AreEqual(800, plan.Bounds.Height);
	}

	[TestMethod]
	public void ARectangleFarOffEveryScreen_IsMovedOntoOne_NotDropped()
	{
		foreach (var saved in new[] { new WindowPlacement(9000, 9000, 1000.0, 600.0, false), new WindowPlacement(-5000, -400, 1000.0, 600.0, false), new WindowPlacement(1850, 100, 1280.0, 800.0, false) })
		{
			WindowFitPlan? plan = Resolve(saved, 1.0, s_primary);

			Assert.IsNotNull(plan);
			Assert.IsTrue(IsInside(plan.Bounds, s_primary.WorkingArea), saved.ToString());
			Assert.IsTrue(plan.Bounds.Width >= 1000 && plan.Bounds.Height >= 500, "Never below the least size of the window.");
		}
	}

	[TestMethod]
	public void APlaceOnAScreenToTheLeftOrAbove_HasNegativeCoordinates_AndIsKeptWhileThatScreenIsThere()
		=> Assert.AreEqual(new WindowBounds(-1200, -50, 1000, 600), Resolve(new WindowPlacement(-1200, -50, 1000.0, 600.0, false), 1.0, s_primary, s_left)?.Bounds);

	[TestMethod]
	public void ASizeLargerThanTheWorkArea_IsShrunkToIt()
	{
		WindowFitPlan? plan = Resolve(new WindowPlacement(0, 0, 5000.0, 4000.0, true), 1.0, s_primary);

		Assert.IsNotNull(plan);
		Assert.IsTrue(IsInside(plan.Bounds, s_primary.WorkingArea));
	}

	[TestMethod]
	[DataRow(0.0, 600.0)]
	[DataRow(1000.0, 0.0)]
	[DataRow(-5.0, 600.0)]
	[DataRow(40000.0, 600.0)]
	[DataRow(double.NaN, 600.0)]
	public void ASizeThatIsNotASize_IsNotUsed(double width, double height)
		=> Assert.IsNull(Resolve(new WindowPlacement(0, 0, width, height, false), 1.0, s_primary));

	[TestMethod]
	public void ACoordinateNoDesktopCanHave_IsNotUsed()
		=> Assert.IsNull(Resolve(new WindowPlacement(int.MaxValue, 0, 1000.0, 600.0, false), 1.0, s_primary));

	[TestMethod]
	public void NothingSaved_OrNoScreen_GivesTheDefault()
	{
		Assert.IsNull(Resolve(null, 1.0, s_primary));
		Assert.IsNull(Resolve(new WindowPlacement(0, 0, 1000.0, 600.0, false), 1.0));
	}

	[TestMethod]
	public void ASizeWithoutAPosition_IsCenteredOnThePrimaryScreen_AndNeverLargerThanItsWorkArea()
	{
		Assert.AreEqual(new WindowBounds(425, 220, 1070, 600), Resolve(new WindowPlacement(null, null, 1070.0, 600.0, false), 1.0, s_right, s_primary)?.Bounds);
		Assert.AreEqual(new WindowBounds(0, 0, 1920, 1040), Resolve(new WindowPlacement(null, null, 5000.0, 4000.0, true), 1.0, s_primary)?.Bounds);
	}

	[TestMethod]
	public void TheSizeIsInUnits_SoTheSameSavedSizeIsBiggerInPixelsOnAMonitorOfAHigherScale()
	{
		var saved = new WindowPlacement(100, 100, 1000.0, 600.0, false);

		Assert.AreEqual((1000, 600), saved.GetPixelSize(1.0));
		Assert.AreEqual((1500, 900), saved.GetPixelSize(1.5));
		Assert.AreEqual((2000, 1200), saved.GetPixelSize(2.0));
	}

	[TestMethod]
	public void ARestoreOnAMonitorOfAnotherScale_KeepsTheSizeStable_AcrossTwoSaveAndRestoreCycles()
	{
		// The window was last closed on a 100 % monitor at 1280 x 800 units and is restored on a 200 % monitor, then on a 150 % one: each close saves what WPF reports in pixels at that scale.
		WindowPlacement first = WindowPlacement.Capture(new WindowBounds(100, 100, 1280, 800), 1.0, isMaximized: false);

		(int width, int height) = first.GetPixelSize(2.0);
		WindowPlacement second = WindowPlacement.Capture(new WindowBounds(100, 100, width, height), 2.0, isMaximized: false);

		(width, height) = second.GetPixelSize(1.5);
		WindowPlacement third = WindowPlacement.Capture(new WindowBounds(100, 100, width, height), 1.5, isMaximized: true);

		Assert.AreEqual(1280.0, first.Width);
		Assert.AreEqual(1280.0, second.Width, "2560 px at 200 % are 1280 units.");
		Assert.AreEqual(1280.0, third.Width, "1920 px at 150 % are 1280 units.");
		Assert.AreEqual(800.0, third.Height);
		Assert.IsTrue(third.IsMaximized, "The maximized state is part of the placement and survives.");
	}

	[TestMethod]
	public void TheOldSizeIsInUnits_SoOnlyTheDefaultSizeIsNotAChoice_AtAnyScale()
	{
		// The released old IDE is DPI-unaware (app.manifest: dpiAware false, dpiAwareness unaware), so its saved size is in units at every display scale.
		Assert.IsTrue(new LegacyTombIdeConfiguration { WindowWidth = 1070, WindowHeight = 640 }.HasDefaultWindowSize);
		Assert.IsFalse(new LegacyTombIdeConfiguration { WindowWidth = 1605, WindowHeight = 960 }.HasDefaultWindowSize, "A genuine choice of 1605 x 960 is not the default.");
		Assert.IsFalse(new LegacyTombIdeConfiguration { WindowWidth = 1500, WindowHeight = 900 }.HasDefaultWindowSize);
	}

	[TestMethod]
	public void AnImportedSizeIsTakenAsItIs_SoAt150PercentA1500x900WindowOpensAs2250x1350Pixels()
	{
		// The old IDE showed this window at 1500 x 900 units, which are 2250 x 1350 pixels at 150 %: the import must not divide the size by the scale again.
		var screen = new ScreenDescriptor(new WindowBounds(0, 0, 3840, 2100), IsPrimary: true);
		var imported = new WindowPlacement(null, null, 1500.0, 900.0, false);

		WindowFitPlan? plan = Resolve(imported, 1.5, screen);

		Assert.AreEqual(2250, plan?.Bounds.Width);
		Assert.AreEqual(1350, plan?.Bounds.Height);
	}
}
