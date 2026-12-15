using System.Windows;
using System.Windows.Controls;
using TombIDE.Wpf.Controls;
using static TombIDE.Wpf.Tests.Views.LevelViewTestSupport;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The shape of the footer of a page (round 4, F48): Cancel at the far left, and the buttons that go on (Back, Next, Create, Import, Update) together at the right edge, 8 px apart.
/// </summary>
internal static class FooterLayout
{
	/// <summary>
	/// Asserts that Cancel is in the left column of the footer of the page and the other buttons are in the right one.
	/// </summary>
	/// <param name="view">The page, laid out.</param>
	/// <param name="cancelId">The automation id of Cancel.</param>
	/// <param name="otherIds">The automation ids of the buttons that sit at the right, from left to right; none while the footer is a progress bar.</param>
	public static void AssertCancelLeftAndTheOthersRight(FrameworkElement view, string cancelId, params string[] otherIds)
	{
		PageFrame frame = FindAll<PageFrame>(view).Single();
		var footer = (FrameworkElement)frame.Footer;

		double Left(FrameworkElement element)
			=> element.TranslatePoint(new Point(0, 0), footer).X;

		Button cancel = ById<Button>(view, cancelId);

		Assert.IsTrue(cancel.ActualWidth > 0, cancelId + " is shown.");
		Assert.AreEqual(0.0, Left(cancel), 1.0, "Cancel is at the far left of the footer.");

		double previousRight = Left(cancel) + cancel.ActualWidth;

		foreach (string id in otherIds)
		{
			Button button = ById<Button>(view, id);

			Assert.IsTrue(button.ActualWidth > 0, id + " is shown.");
			Assert.IsTrue(Left(button) > previousRight, id + " is to the right of the buttons before it.");

			if (id != otherIds[0])
				Assert.AreEqual(8.0, Left(button) - previousRight, 1.0, id + " is 8 px from the button before it.");

			previousRight = Left(button) + button.ActualWidth;
		}

		if (otherIds.Length > 0)
			Assert.AreEqual(footer.ActualWidth, previousRight, 1.0, "The buttons that go on end at the right edge of the footer.");
	}
}
