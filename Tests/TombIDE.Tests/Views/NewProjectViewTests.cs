using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.Core.Engines;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.ProjectSetup;
using TombIDE.Tests.Infrastructure;
using TombIDE.Views;
using TombLib.Workbench.Wpf.Controls;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Views;

/// <summary>
/// The New Project page: the XAML loads with the DarkUI theme, the grid of the design holds (an engine list of 272 px beside the fields in a column of 872 px),
/// the Markdown of the About panel is rendered, the offline state shows Retry, step 2 shows the rows of the engine, and the busy state shows the progress bar. The pictures land in
/// <see cref="WpfTestHost.RenderFolder"/>.
/// </summary>
[TestClass]
public class NewProjectViewTests
{
	private static IEnumerable<T> FindAll<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, index);

			if (child is T match)
				yield return match;

			foreach (T deeper in FindAll<T>(child))
				yield return deeper;
		}
	}

	private static string AutomationId(DependencyObject element)
		=> System.Windows.Automation.AutomationProperties.GetAutomationId(element);

	private static NewProjectViewModel CreatePage(ShellParts parts, params string[] shipped)
	{
		foreach (string engineId in shipped)
			parts.ShipPackage(engineId);

		parts.Shell.ShowNewProject();

		var page = (NewProjectViewModel)(parts.Shell.StartPage.Current ?? throw new AssertFailedException("No page."));

		WpfTestHost.Await(page.LoadAsync());

		return page;
	}

	[TestMethod]
	public void StepOneHasTheEngineListOf272PixelsBesideTheFieldsAndTheRenderedAboutText()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			NewProjectViewModel page = CreatePage(parts, EngineIds.Ten, EngineIds.Trle);

			page.ProjectName = "Verdant Temple";

			var view = new NewProjectView { DataContext = page };

			_ = WpfTestHost.Render(view, 1200, 760, "new-project-step1");

			ListBox engines = FindAll<ListBox>(view).Single(static list => AutomationId(list) == "EngineList");

			Assert.AreEqual(272, engines.ActualWidth, "The engine list is 272 px wide (the grid is 272 / 24 / 544).");
			Assert.IsTrue(page.Engines.Count > 1, "The catalog offers several engines.");
			Assert.AreEqual(page.Engines.Count, engines.Items.Count, "The list has a row for every engine that new projects are offered.");

			TextBox name = FindAll<TextBox>(view).Single(static box => AutomationId(box) == "NewName");
			TextBox location = FindAll<TextBox>(view).Single(static box => AutomationId(box) == "NewLocation");

			Assert.AreEqual("Verdant Temple", name.Text);
			Assert.AreEqual(name.ActualWidth, location.ActualWidth, 0.5, "The name box has the width of the location box, so that Browse ends on the column edge.");
			Assert.AreEqual(engines.TranslatePoint(new Point(engines.ActualWidth, 0), view).X + 24, name.TranslatePoint(new Point(0, 0), view).X, 1.0, "24 px between the list and the fields.");

			MarkdownView about = FindAll<MarkdownView>(view).Single();

			Assert.AreEqual("About ten", about.Markdown);
			Assert.IsNotNull(about.Child, "The Markdown is rendered.");

			Button next = FindAll<Button>(view).First(static button => AutomationId(button) == "NewNext");

			Assert.IsTrue(next.IsEnabled);
			Assert.IsTrue(next.IsDefault, "Next is the default button of step 1.");

			Button cancel = FindAll<Button>(view).First(static button => AutomationId(button) == "NewCancel");

			Assert.IsTrue(cancel.IsCancel, "Esc cancels the wizard.");
			Assert.IsTrue(next.ActualWidth >= 75 && cancel.ActualWidth >= 75, "The footer buttons are at least 75 px wide: " + next.ActualWidth + " and " + cancel.ActualWidth);

			FooterLayout.AssertCancelLeftAndTheOthersRight(view, "NewCancel", "NewNext");
		});
	}

	[TestMethod]
	public void TheColumnOfThePageIsCenteredAndAtMost872PixelsWide()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			NewProjectViewModel page = CreatePage(parts, EngineIds.Ten);
			var view = new NewProjectView { DataContext = page };

			_ = WpfTestHost.Render(view, 1500, 700, "new-project-wide");

			ListBox engines = FindAll<ListBox>(view).Single(static list => AutomationId(list) == "EngineList");
			double left = engines.TranslatePoint(new Point(0, 0), view).X;

			Assert.AreEqual((1500 - 872) / 2.0 + 16, left, 1.5, "The column is centered: " + left);
		});
	}

	[TestMethod]
	public void TheOfflineStateFadesTheEnginesWithoutAPackageAndShowsRetry()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			NewProjectViewModel page = CreatePage(parts, EngineIds.Ten, EngineIds.Trle);
			var view = new NewProjectView { DataContext = page };

			_ = WpfTestHost.Render(view, 1200, 700, "new-project-offline");

			Button retry = FindAll<Button>(view).Single(static button => AutomationId(button) == "EnginesRetry");
			Button install = FindAll<Button>(view).Single(static button => AutomationId(button) == "EnginesInstall");

			Assert.IsTrue(page.IsOffline);
			Assert.IsTrue(retry.ActualWidth > 0 && install.ActualWidth > 0, "Retry and Install from File... share the header of the list.");

			ListBoxItem[] rows = [.. FindAll<ListBoxItem>(view).Where(static item => item.DataContext is EngineRowViewModel)];

			Assert.AreEqual(7, rows.Length);

			double fadedBadge = FindAll<Image>(rows[2]).First(static image => image.Style is not null).Opacity;
			double normalBadge = FindAll<Image>(rows[0]).First(static image => image.Style is not null).Opacity;

			Assert.AreEqual(1.0, normalBadge);
			Assert.IsTrue(fadedBadge < 1.0, "The identity of an engine without a package is faded.");
		});
	}

	[TestMethod]
	public void StepTwoShowsTheRowsOfTheEngineAndKeepsTheGridOfStepOne()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			foreach (EngineDefinition engine in EngineCatalog.BuiltIn.Engines.Where(static engine => engine.OfferedForNewProjects))
				parts.ShipPackage(engine.Id);

			NewProjectViewModel page = CreatePage(parts, EngineIds.Ten);

			page.SelectedEngine = page.Engines.Single(static row => row.Offer.Engine.Id == EngineIds.Trng);
			page.ProjectName = "Salt Caverns";
			page.NextCommand.Execute(null);

			var view = new NewProjectView { DataContext = page };

			_ = WpfTestHost.Render(view, 1200, 760, "new-project-step2-trng");

			string[] defaults = [.. FindAll<RadioButton>(view).Select(static radio => radio.Content?.ToString() ?? string.Empty)];

			Assert.IsTrue(defaults.Length >= 6, "Levels, Script and Plugins have two radio buttons each: " + defaults.Length);
			Assert.IsTrue(FindAll<CheckBox>(view).Any(static box => AutomationId(box) == "NewFlep"), "TRNG adds FLEP.");

			Button back = FindAll<Button>(view).Single(static button => AutomationId(button) == "NewBack");
			Button create = FindAll<Button>(view).Single(static button => AutomationId(button) == "NewCreate");

			Assert.IsTrue(create.IsDefault, "Create is the default button of step 2.");
			Assert.IsTrue(back.IsEnabled);

			Button cancel = FindAll<Button>(view).Single(static button => AutomationId(button) == "NewCancel");
			double Left(Button button) => button.TranslatePoint(new Point(0, 0), view).X;

			Assert.IsTrue(cancel.IsCancel, "Esc cancels the wizard.");
			Assert.IsTrue(Left(cancel) < Left(back), "Cancel is at the far left of the footer.");
			Assert.AreEqual(8, Left(create) - (Left(back) + back.ActualWidth), 0.5, "Back and Create are 8 px apart.");

			FooterLayout.AssertCancelLeftAndTheOthersRight(view, "NewCancel", "NewBack", "NewCreate");

			page.BackCommand.Execute(null);
			page.SelectedEngine = page.Engines.Single(static row => row.Offer.Engine.Id == EngineIds.Tr2x);
			page.NextCommand.Execute(null);

			_ = WpfTestHost.Render(view, 1200, 760, "new-project-step2-tr2x");

			Assert.IsTrue(FindAll<TextBox>(view).Any(static box => AutomationId(box) == "NewMusicPath"), "TR2X has the Music row.");
		});
	}

	[TestMethod]
	public void WhileTheProjectIsCreatedTheFooterIsOneProgressBarAndCancel()
	{
		using var parts = new ShellParts();
		var creator = new WaitingCreator();

		parts.Creator = creator;

		WpfTestHost.Run(() =>
		{
			NewProjectViewModel page = CreatePage(parts, EngineIds.Ten);

			page.ProjectName = "Verdant Temple";
			page.NextCommand.Execute(null);

			var view = new NewProjectView { DataContext = page };
			Task creation = page.CreateCommand.ExecuteAsync(null);

			WpfTestHost.WaitUntil(() => creator.Started, "the creation to start");

			creator.Progress?.Report(new ProjectCreationProgress(ProjectCreationStep.Extracting, 0.65));
			WpfTestHost.Flush();

			_ = WpfTestHost.Render(view, 1200, 700, "new-project-creating");

			ProgressBar bar = FindAll<ProgressBar>(view).Single();

			Assert.AreEqual(0.65, bar.Value, 0.001);
			Assert.AreEqual(24, ((FrameworkElement)bar.Parent).ActualHeight, "The progress bar is 24 px tall.");
			Assert.IsFalse(FindAll<Button>(view).Single(static button => AutomationId(button) == "NewCreate").IsVisible);

			page.CancelCommand.Execute(null);

			WpfTestHost.Await(creation);
		});
	}

	private sealed class WaitingCreator : IProjectCreator
	{
		public volatile bool Started;

		public IProgress<ProjectCreationProgress>? Progress { get; private set; }

		public async Task<ProjectCreationResult> CreateAsync(NewProjectRequest request, IProgress<ProjectCreationProgress>? progress = null, CancellationToken cancellationToken = default)
		{
			Progress = progress;
			Started = true;

			await Task.Delay(Timeout.Infinite, cancellationToken);

			throw new InvalidOperationException("Unreachable.");
		}
	}
}
