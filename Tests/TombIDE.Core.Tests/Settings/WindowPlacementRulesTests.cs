using Nickelony.Toolkit.Windowing;
using TombIDE.Core.Settings;

namespace TombIDE.Core.Tests.Settings;

/// <summary>
/// Whether the place that the main window saved can be used on the screens of today: a screen that shows enough of it, or else the default size, centered.
/// </summary>
[TestClass]
public class WindowPlacementRulesTests
{
	private static readonly ScreenDescriptor s_primary = new(new WindowBounds(0, 0, 1920, 1040), IsPrimary: true);
	private static readonly ScreenDescriptor s_right = new(new WindowBounds(1920, 0, 2560, 1400), IsPrimary: false);
	private static readonly ScreenDescriptor s_left = new(new WindowBounds(-1280, -100, 1280, 1024), IsPrimary: false);

	private static WindowBounds? Resolve(WindowPlacement? saved, params ScreenDescriptor[] screens)
		=> WindowPlacementRules.Resolve(saved, screens);

	[TestMethod]
	public void APlaceOnAScreenThatExists_IsUsedAsItWas()
	{
		WindowBounds? bounds = Resolve(new WindowPlacement(100, 80, 1280, 800, false), s_primary);

		Assert.AreEqual(new WindowBounds(100, 80, 1280, 800), bounds);
	}

	[TestMethod]
	public void APlaceOnASecondScreen_IsUsedWhileThatScreenIsThere_AndNotWhenItIsGone()
	{
		var saved = new WindowPlacement(2200, 100, 1280, 800, true);

		Assert.AreEqual(new WindowBounds(2200, 100, 1280, 800), Resolve(saved, s_primary, s_right));
		Assert.IsNull(Resolve(saved, s_primary), "The monitor is gone: the window opens at its default size, centered.");
	}

	[TestMethod]
	public void APlaceOnAScreenToTheLeftOrAbove_HasNegativeCoordinates_AndIsUsed()
	{
		Assert.IsNotNull(Resolve(new WindowPlacement(-1200, -50, 1000, 600, false), s_primary, s_left));
		Assert.IsNull(Resolve(new WindowPlacement(-1200, -50, 1000, 600, false), s_primary));
	}

	[TestMethod]
	public void ARectangleThatNoWorkAreaShowsEnoughOf_IsNotUsed()
	{
		// Only a sliver at the left edge of the primary screen.
		Assert.IsNull(Resolve(new WindowPlacement(1850, 100, 1280, 800, false), s_primary), "70 px of width are on the screen.");

		// The title bar is below the bottom of the work area.
		Assert.IsNull(Resolve(new WindowPlacement(100, 1030, 1280, 800, false), s_primary));

		// The title bar is far above the work area.
		Assert.IsNull(Resolve(new WindowPlacement(100, -400, 1280, 800, false), s_primary));
	}

	[TestMethod]
	public void ARectangleThatShowsEnoughOfItself_IsUsedEvenWhenPartOfItIsOffTheScreen()
	{
		Assert.IsNotNull(Resolve(new WindowPlacement(-400, 100, 1280, 800, false), s_primary));
		Assert.IsNotNull(Resolve(new WindowPlacement(1000, 700, 1280, 800, false), s_primary));
	}

	[TestMethod]
	[DataRow(0, 600)]
	[DataRow(1000, 0)]
	[DataRow(-5, 600)]
	[DataRow(40000, 600)]
	public void ASizeThatIsNotASize_IsNotUsed(int width, int height)
		=> Assert.IsNull(Resolve(new WindowPlacement(0, 0, width, height, false), s_primary));

	[TestMethod]
	public void ACoordinateFarOutsideAnyDesktop_IsNotUsed()
		=> Assert.IsNull(Resolve(new WindowPlacement(int.MaxValue, 0, 1000, 600, false), s_primary));

	[TestMethod]
	public void NothingSaved_OrNoScreen_GivesTheDefault()
	{
		Assert.IsNull(Resolve(null, s_primary));
		Assert.IsNull(Resolve(new WindowPlacement(0, 0, 1000, 600, false)));
	}

	[TestMethod]
	public void ASizeWithoutAPosition_IsCenteredOnThePrimaryScreen_AndNeverLargerThanItsWorkArea()
	{
		Assert.AreEqual(new WindowBounds(425, 220, 1070, 600), Resolve(new WindowPlacement(null, null, 1070, 600, false), s_right, s_primary));
		Assert.AreEqual(new WindowBounds(0, 0, 1920, 1040), Resolve(new WindowPlacement(null, null, 5000, 4000, true), s_primary));
	}

	[TestMethod]
	public void AMaximizedWindowIsPlacedByItsRestoreBounds()
	{
		var saved = new WindowPlacement(100, 80, 1280, 800, true);

		Assert.AreEqual(new WindowBounds(100, 80, 1280, 800), Resolve(saved, s_primary));
	}
}
