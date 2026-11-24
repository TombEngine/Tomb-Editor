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

	[TestMethod]
	public void AnEmptyList_HasOneWatermark_AndAClosedWindowDoesNotHoldIt() => WpfTestHost.RunAsync(async () =>
	{
		WeakReference list = ShowAndCloseAList();

		for (int i = 0; i < 5 && list.IsAlive; i++)
		{
			GC.Collect();
			GC.WaitForPendingFinalizers();
			WpfTestHost.Flush();
		}

		Assert.IsFalse(list.IsAlive, "The tracker of the property that watches the items source must not keep a list that left its tree.");

		await Task.CompletedTask;
	});

	[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
	private static WeakReference ShowAndCloseAList()
	{
		var list = new ListBox();
		var window = new Window { Content = list, Width = 300, Height = 200 };

		WatermarkService.SetWatermark(list, "Nothing here");
		window.Show();
		window.UpdateLayout();

		Assert.AreEqual(1, WatermarkService.GetAdornerCount(list));

		window.Content = null;
		window.Close();
		WpfTestHost.Flush();

		return new WeakReference(list);
	}

	[TestMethod]
	public void ABoxThatIsMovedToAnotherParent_KeepsItsWatermark() => WpfTestHost.RunAsync(async () =>
	{
		var box = new TextBox();
		var first = new Grid();
		var second = new Grid();
		var host = new Grid();
		var window = new Window { Content = host, Width = 300, Height = 200 };

		host.Children.Add(first);
		host.Children.Add(second);
		first.Children.Add(box);
		WatermarkService.SetWatermark(box, "Search");
		window.Show();

		try
		{
			window.UpdateLayout();

			// A move: the new parent loads the box and the old one unloads it, in the order that a dock gives them.
			first.Children.Remove(box);
			second.Children.Add(box);
			window.UpdateLayout();
			WpfTestHost.Flush();

			Assert.AreEqual(1, WatermarkService.GetAdornerCount(box), "The watermark is there after the move.");
		}
		finally
		{
			window.Close();
		}

		await Task.CompletedTask;
	});

	[TestMethod]
	public void AListThatIsMovedToAnotherParent_StillLooksAgainWhenItsItemsSourceIsReplaced() => WpfTestHost.RunAsync(async () =>
	{
		var list = new ListBox();
		var first = new Grid();
		var second = new Grid();
		var host = new Grid();
		var window = new Window { Content = host, Width = 300, Height = 200 };

		host.Children.Add(first);
		host.Children.Add(second);
		first.Children.Add(list);
		WatermarkService.SetWatermark(list, "Nothing here");
		window.Show();

		try
		{
			window.UpdateLayout();

			// A move: the new parent loads the list and the old one unloads it, in the order that a dock gives them.
			first.Children.Remove(list);
			second.Children.Add(list);
			window.UpdateLayout();
			WpfTestHost.Flush();

			// The watermark was drawn by an earlier look; take it away, and let only a change of the items source ask for another.
			var layer = System.Windows.Documents.AdornerLayer.GetAdornerLayer(list)!;

			foreach (System.Windows.Documents.Adorner adorner in layer.GetAdorners(list) ?? [])
				layer.Remove(adorner);

			Assert.AreEqual(0, WatermarkService.GetAdornerCount(list));

			list.ItemsSource = Array.Empty<int>();
			WpfTestHost.Flush();

			Assert.AreEqual(1, WatermarkService.GetAdornerCount(list), "The replaced items source made the list look again.");
		}
		finally
		{
			window.Close();
		}

		await Task.CompletedTask;
	});

	[TestMethod]
	public void ABoxThatMovesToAnotherWindow_LeavesTheLayerOfTheFirstOne_AndHasOneWatermarkInTheSecond() => WpfTestHost.RunAsync(async () =>
	{
		var box = new TextBox();
		var first = new Window { Content = box, Width = 300, Height = 120 };
		var second = new Window { Width = 300, Height = 120 };

		WatermarkService.SetWatermark(box, "Search");
		first.Show();
		first.UpdateLayout();

		Assert.AreEqual(1, WatermarkService.GetAdornerCount(box));

		try
		{
			// The box goes from one tree to the other; the layer of the first window must let the adorner go, or the second layer cannot take it.
			first.Content = null;
			second.Content = box;
			second.Show();
			second.UpdateLayout();
			WpfTestHost.Flush();

			Assert.AreEqual(1, WatermarkService.GetAdornerCount(box), "The watermark is in the layer of the window that shows the box now.");
		}
		finally
		{
			first.Close();
			second.Content = null;
			second.Close();
		}

		await Task.CompletedTask;
	});
}
