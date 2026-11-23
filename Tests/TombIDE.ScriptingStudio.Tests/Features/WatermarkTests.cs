using DarkUI.WPF;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The placeholder of the search boxes (owner feedback F9, F13): one adorner per box, however often the box is loaded, loses the focus or is shown again, because a second
/// copy draws the text over itself, bold and smeared.
/// </summary>
[TestClass]
public class WatermarkTests
{
	private static void RaiseLoaded(FrameworkElement element)
		=> element.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

	private static void RaiseLostFocus(TextBox box)
		=> box.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, Environment.TickCount, null, null) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });

	[TestMethod]
	public void AnEmptyBox_HasOneWatermark_NoMatterHowOftenItLoadsOrLosesTheFocus() => WpfTestHost.RunAsync(() =>
	{
		var box = new TextBox();
		var window = new Window { Content = box, Width = 300, Height = 120 };

		WatermarkService.SetWatermark(box, "Type to filter");
		window.Show();

		try
		{
			window.UpdateLayout();

			Assert.AreEqual(1, WatermarkService.GetAdornerCount(box));

			for (int i = 0; i < 5; i++)
			{
				RaiseLoaded(box);
				RaiseLostFocus(box);
			}

			WatermarkService.SetWatermark(box, "Type to filter the files");

			Assert.AreEqual(1, WatermarkService.GetAdornerCount(box), "Loaded, a lost focus and a new text never add a second adorner.");

			box.Text = "abc";

			Assert.AreEqual(0, WatermarkService.GetAdornerCount(box), "A box with text shows no watermark.");

			box.Text = string.Empty;

			Assert.AreEqual(1, WatermarkService.GetAdornerCount(box));
		}
		finally
		{
			window.Close();
		}

		return Task.CompletedTask;
	});

	[TestMethod]
	public void ABoxThatLeavesTheTreeAndComesBack_HasOneWatermarkAgain() => WpfTestHost.RunAsync(() =>
	{
		var box = new TextBox();
		var host = new Grid();
		var window = new Window { Content = host, Width = 300, Height = 120 };

		host.Children.Add(box);
		WatermarkService.SetWatermark(box, "Search");
		window.Show();

		try
		{
			window.UpdateLayout();

			for (int i = 0; i < 3; i++)
			{
				host.Children.Remove(box);
				window.UpdateLayout();
				host.Children.Add(box);
				window.UpdateLayout();
			}

			Assert.AreEqual(1, WatermarkService.GetAdornerCount(box));
		}
		finally
		{
			window.Close();
		}

		return Task.CompletedTask;
	});
}
