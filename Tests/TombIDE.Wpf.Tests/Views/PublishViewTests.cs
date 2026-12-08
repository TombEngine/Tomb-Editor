using System.Windows;
using System.Windows.Controls;
using TombIDE.Core.Tests.Shell;
using TombIDE.Fixtures;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Publish;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using static TombIDE.Wpf.Tests.Views.LevelViewTestSupport;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The Publish page (plan step 6.7, design V18): the XAML loads with the DarkUI theme on an STA thread, the archive file, its contents and the README (at the full width) are one column, the footer has the
/// reminder and Generate Archive, and a project without a studio gets a plain text box in the place of the editor. The pictures land in <see cref="WpfTestHost.RenderFolder"/>.
/// </summary>
[TestClass]
public class PublishViewTests
{
	private static PublishPageViewModel OpenPage(ShellParts parts)
	{
		FixtureProject fixture = parts.Workspace.CreateProject(EngineIds.Ten, name: "Verdant Temple");

		FixtureContent.AddGameFiles(fixture);

		ProjectSessionViewModel session = WpfTestHost.Await(parts.Shell.OpenProjectAsync(fixture.TrprojPath)).Session ?? throw new AssertFailedException("The project did not open.");
		var levels = (LevelManagerPageViewModel)session.CurrentPage!;

		WpfTestHost.Await(levels.Loaded);
		WpfTestHost.Await(levels.PublishCommand.ExecuteAsync(null));

		var page = (PublishPageViewModel)session.CurrentPage!;

		WpfTestHost.Await(page.Loaded);

		return page;
	}

	[TestMethod]
	public void TheReadmeIsOnTheLeftTheArchiveAndItsContentsOnTheRightAndTheFooterHasTheReminder()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			PublishPageViewModel page = OpenPage(parts);
			var view = new PublishView { DataContext = page };

			// The view is not in a window, so the event that puts the editor in its place is raised by hand.
			view.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

			WpfTestHost.Await(view.EditorReady);

			_ = WpfTestHost.Render(view, 1280, 800, "publish-ready");

			Border editorHost = ById<Border>(view, "PublishReadme");
			TextBox path = ById<TextBox>(view, "PublishPath");
			Button generate = ById<Button>(view, "PublishGenerate");

			Assert.AreEqual(page.ArchivePath, path.Text);
			Assert.IsTrue(editorHost.TranslatePoint(new Point(0, 0), view).Y > path.TranslatePoint(new Point(0, 0), view).Y, "The README is below the archive file (F57).");
			Assert.AreEqual(editorHost.ActualWidth, path.ActualWidth + 8 + ById<Button>(view, "PublishBrowse").ActualWidth, 1.0, "The archive file and the README have the same width.");
			Assert.IsTrue(editorHost.ActualWidth >= 800, "The README has the whole column of the page: " + editorHost.ActualWidth);
			Assert.IsTrue(editorHost.ActualHeight >= 300, "The README keeps the height that is left: " + editorHost.ActualHeight);
			Assert.IsTrue(generate.IsDefault);
			Assert.IsTrue(generate.IsEnabled);
			Assert.AreEqual(Visibility.Visible, generate.Visibility);
			Assert.AreEqual(3, ById<ItemsControl>(view, "PublishPlan").Items.Count);
			Assert.IsInstanceOfType(editorHost.Child, typeof(TextBox), "A project without a studio has a plain text box.");

			var fallback = (TextBox)editorHost.Child;

			Assert.AreEqual(VerticalAlignment.Top, fallback.VerticalContentAlignment, "The text starts at the top.");
			Assert.IsTrue(fallback.ActualHeight >= editorHost.ActualHeight - 4, "The fallback fills the height of its host: " + fallback.ActualHeight + " of " + editorHost.ActualHeight);
			Assert.IsTrue(fallback.ActualHeight > 100, "It is not the one line of a text box: " + fallback.ActualHeight);
		});
	}

	[TestMethod]
	public void WhileTheArchiveIsWrittenCancelIsAtTheFarLeftOfTheFooterAndTheProgressBarIsToItsRight()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			PublishPageViewModel page = OpenPage(parts);
			var view = new PublishView { DataContext = page };

			// The page is busy while it writes the archive; the state is set the way the page sets it, which only the page itself can.
			typeof(OperationPageViewModelBase).GetProperty(nameof(OperationPageViewModelBase.IsBusy))!.GetSetMethod(nonPublic: true)!.Invoke(page, [true]);

			_ = WpfTestHost.Render(view, 1280, 800, "publish-busy");

			FooterLayout.AssertCancelLeftAndTheOthersRight(view, "PublishCancel");

			Button cancel = ById<Button>(view, "PublishCancel");
			ProgressBar bar = FindAll<ProgressBar>(view).Single();

			Assert.IsTrue(bar.TranslatePoint(new Point(0, 0), view).X > cancel.TranslatePoint(new Point(cancel.ActualWidth, 0), view).X, "The progress bar is to the right of Cancel.");
		});
	}

	[TestMethod]
	public void TheTextOfTheBoxIsTheReadmeOfThePage()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			PublishPageViewModel page = OpenPage(parts);
			var view = new PublishView { DataContext = page };

			view.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

			WpfTestHost.Await(view.EditorReady);

			_ = WpfTestHost.Render(view, 1280, 800, "publish-readme");

			var box = (TextBox)ById<Border>(view, "PublishReadme").Child;

			box.Text = "Verdant Temple";

			Assert.AreEqual("Verdant Temple", page.ReadmeText);
		});
	}

	[TestMethod]
	public void AfterTheArchiveIsMadeTheFooterOffersShowInExplorerAndGenerateAgain()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			PublishPageViewModel page = OpenPage(parts);
			var view = new PublishView { DataContext = page };

			WpfTestHost.Await(page.GenerateCommand.ExecuteAsync(null));

			_ = WpfTestHost.Render(view, 1280, 800, "publish-done");

			Assert.AreEqual(PublishPageState.Done, page.State);
			Assert.AreEqual(Visibility.Visible, ById<Button>(view, "PublishGenerateAgain").Visibility);
			Assert.AreEqual(Visibility.Collapsed, ById<Button>(view, "PublishGenerate").Visibility);
			StringAssert.StartsWith(ById<TextBlock>(view, "PublishDone").Text, "TombIDE.Shell.Publish.Done.Text(");
		});
	}
}
