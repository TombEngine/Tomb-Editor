using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TestSupport;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Shell.Switcher;
using TombIDE.Tests.Infrastructure;
using TombIDE.Views;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Views;

/// <summary>
/// The Help button of the title bar sits right beside the caption buttons of the window. Its column shares its width with the logo column, so a logo button wider than the buttons on the right
/// (the start page, where only Help is there, or a long project name) must not push Help away from the caption buttons.
/// </summary>
[TestClass]
public class TitleBarLayoutTests
{
	[TestMethod]
	public void HelpSitsBesideTheCaptionButtons_OnTheStartPage()
	{
		using ShellParts parts = new(static self => self.StandardPages());

		WpfTestHost.Run(() => AssertHelpBesideTheCaptionButtons(parts));
	}

	[TestMethod]
	public void HelpSitsBesideTheCaptionButtons_WithALongProjectName()
	{
		using ShellParts parts = new(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			_ = WpfTestHost.Await(parts.OpenAsync("The Long Forgotten Catacombs Below The Sunken Archive", EngineIds.Ten));

			AssertHelpBesideTheCaptionButtons(parts);
		});
	}

	[TestMethod]
	public void TheListOfOpenProjects_OpensWithAnEmptyFilter_AndDownGoesFromTheFilterToTheFirstRow()
	{
		using ShellParts parts = new(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			for (int i = 1; i <= SwitcherViewModel.FilterThreshold; i++)
				_ = WpfTestHost.Await(parts.OpenAsync("Temple " + i));

			_ = WpfTestHost.Await(parts.OpenAsync("Moss Garden"));

			Window window = TitleBarHitTestTests.Show(parts, out TitleBarView view);

			try
			{
				var filter = (SearchBox)view.FindName("FilterBox");
				var list = (ListBox)view.FindName("SwitcherList");

				parts.Switcher.IsOpen = true;
				WpfTestHost.Flush();
				filter.SetCurrentValue(TextBox.TextProperty, "temple 3");

				// The list closes before the typing ended.
				parts.Switcher.IsOpen = false;
				WpfTestHost.Flush();
				parts.Switcher.IsOpen = true;
				WpfTestHost.Flush();

				Assert.AreEqual(string.Empty, filter.Text);
				Assert.AreEqual(string.Empty, parts.Switcher.FilterText);

				filter.SetCurrentValue(TextBox.TextProperty, "temple");

				Assert.IsTrue(SyntheticKeyEvents.Press(filter, Key.Down));
				Assert.AreEqual("temple", parts.Switcher.FilterText);
				Assert.AreSame(parts.Switcher.Entries.First(static entry => entry.IsSelectable), list.SelectedItem);
			}
			finally
			{
				parts.Switcher.IsOpen = false;
				window.Close();
			}
		});
	}

	private static void AssertHelpBesideTheCaptionButtons(ShellParts parts)
	{
		Window window = TitleBarHitTestTests.Show(parts, out TitleBarView view);

		try
		{
			FrameworkElement help = TitleBarHitTestTests.Find(view, "Help");
			FrameworkElement switcher = TitleBarHitTestTests.Find(view, "Switcher");
			double helpRight = help.TranslatePoint(new Point(help.ActualWidth, 0.0), view).X;

			Assert.IsTrue(switcher.ActualWidth + switcher.Margin.Right > Defaults.TitleBar_ButtonsWidth + help.ActualWidth, "The logo column is the wider side, which is the case this guards.");
			Assert.AreEqual(view.ActualWidth - Defaults.TitleBar_ButtonsWidth, helpRight, 1.0, "Help ends where the caption buttons begin.");
		}
		finally
		{
			window.Close();
		}
	}
}
