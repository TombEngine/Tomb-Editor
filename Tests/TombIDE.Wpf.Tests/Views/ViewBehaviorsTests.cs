using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using static TombIDE.Wpf.Tests.Views.LevelViewTestSupport;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The behaviors of DarkUI.WPF on the real views of the shell: the name box that takes the focus with its text selected when a page is shown, and the build output that follows its last line.
/// The views are shown in a window that is off the screen and not activated, so the keyboard focus of the system does not move; the logical focus of the window does.
/// </summary>
[TestClass]
public class ViewBehaviorsTests
{
	private static Window Show(FrameworkElement content, double width, double height)
	{
		var window = new Window
		{
			Content = content,
			Width = width,
			Height = height,
			WindowStartupLocation = WindowStartupLocation.Manual,
			Left = -10000,
			Top = -10000,
			ShowInTaskbar = false,
			ShowActivated = false
		};

		window.Show();

		return window;
	}

	[TestMethod]
	public void TheNewLevelPageGivesTheNameBoxTheFocusWithTheNameSelected()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(ProjectSessionViewModel session, LevelManagerPageViewModel levels) = OpenLevelManager(parts);

			levels.List.CreateCommand.Execute(null);

			var page = (NewLevelPageViewModel)session.CurrentPage!;
			var view = new NewLevelView { DataContext = page };
			Window window = Show(view, 1280, 800);

			try
			{
				WpfTestHost.Flush();

				TextBox name = ById<TextBox>(view, "LevelName");

				Assert.AreSame(name, FocusManager.GetFocusedElement(window), "Only the Level name box has the focus.");
				Assert.AreEqual("New Level", name.SelectedText, "The name is selected, so that typing replaces it.");
			}
			finally
			{
				window.Close();
			}
		});
	}

	[TestMethod]
	public void TheRenameDialogGivesTheNameBoxTheFocusWithTheNameSelected() => WpfTestHost.Run(() =>
	{
		var dialog = new PlainRenameDialog { Name = "Salt Cellar" };
		var view = new RenameDialogView { DataContext = dialog };
		Window window = Show(view, 520, 300);

		try
		{
			WpfTestHost.Flush();

			TextBox name = FindAll<TextBox>(view).First(static box => AutomationId(box) == "RenameName");

			Assert.AreSame(name, FocusManager.GetFocusedElement(window));
			Assert.AreEqual("Salt Cellar", name.SelectedText);
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void TheBuildOutputKeepsItsLastLineInSightWhileLinesAreAdded()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, LevelManagerPageViewModel page) = OpenLevelManager(parts);
			var view = new BuildOutputView { DataContext = page.Build };
			Window window = Show(view, 600, 170);

			try
			{
				parts.Builder.FailingFiles.Add("Salt Cellar.prj2");

				WpfTestHost.Await(page.Build.RebuildAllAsync());
				WpfTestHost.Await(page.Build.WhenIdleAsync());
				WpfTestHost.Flush();

				var lines = (ScrollViewer)view.FindName("LinesScroll");

				Assert.IsTrue(page.Build.Lines.Count > 3, "The build wrote lines.");
				Assert.IsTrue(lines.ScrollableHeight > 0, "The pane is too low to show them all.");
				Assert.AreEqual(lines.ScrollableHeight, lines.VerticalOffset, 0.5, "The last line is in sight.");
			}
			finally
			{
				window.Close();
			}
		});
	}

	private sealed class PlainRenameDialog : RenameDialogViewModel
	{
		public PlainRenameDialog()
			: base(EchoLocalizer.Create(), "Rename", "Play", "Help")
		{ }

		protected override string? ValidateName(string name)
			=> null;

		protected override void Refresh(string name, bool isValid)
		{ }
	}
}
