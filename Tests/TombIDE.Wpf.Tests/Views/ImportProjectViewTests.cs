using DarkUI.WPF.CustomControls;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.Core.Tests.Shell;
using TombIDE.Fixtures;
using TombIDE.Presentation.ProjectSetup;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The Import Project page (plan step 5.3, design V05): the XAML loads with the DarkUI theme, the form has the 148 px label column, the conversion notice shows for a project file of TombIDE 1.x,
/// and the footer has Cancel and the primary button that names the engine. The pictures land in <see cref="WpfTestHost.RenderFolder"/>.
/// </summary>
[TestClass]
public class ImportProjectViewTests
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

	private static ImportProjectViewModel CreatePage(ShellParts parts, bool legacyProjectFile)
	{
		FixtureProject game = parts.Workspace.CreateProject(EngineIds.Ten, new FixtureOptions { WithExternalLevel = false }, "Amber Halls");

		if (!legacyProjectFile)
			File.Delete(game.TrprojPath);

		string executable = game.Absolute("PLAY.exe");

		parts.Dialogs.PickedFile = executable;

		WpfTestHost.Await(parts.Shell.ImportProjectAsync());

		var page = (ImportProjectViewModel)(parts.Shell.StartPage.Current ?? throw new AssertFailedException("No page."));

		WpfTestHost.Await(page.LoadAsync(executable));

		return page;
	}

	[TestMethod]
	public void TheFormHasTheLabelColumnOf148PixelsAndTheButtonNamesTheEngine()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			ImportProjectViewModel page = CreatePage(parts, legacyProjectFile: false);
			var view = new ImportProjectView { DataContext = page };

			_ = WpfTestHost.Render(view, 1200, 760, "import-project");

			FooterLayout.AssertCancelLeftAndTheOthersRight(view, "ImportCancel", "ImportRun");

			TextBox name = FindAll<TextBox>(view).Single(static box => AutomationId(box) == "ImportName");
			TextBox levels = FindAll<TextBox>(view).Single(static box => AutomationId(box) == "ImportLevels");
			TextBlock executable = FindAll<TextBlock>(view).Single(static block => AutomationId(block) == "ImportExecutable");

			Assert.AreEqual("Amber Halls", name.Text);
			Assert.AreEqual(levels.TranslatePoint(new Point(0, 0), view).X, name.TranslatePoint(new Point(0, 0), view).X, 0.5, "The boxes share the value column.");

			TextBlock label = FindAll<TextBlock>(view).First(static block => block.Text.StartsWith("Game", StringComparison.Ordinal));

			Assert.AreEqual(148, name.TranslatePoint(new Point(0, 0), view).X - label.TranslatePoint(new Point(0, 0), view).X, 0.5, "The label column is 148 px.");

			Button run = FindAll<Button>(view).Single(static button => AutomationId(button) == "ImportRun");

			Assert.AreEqual("TombIDE.Shell.ImportProject.ImportButton(Tomb Engine)", run.Content);
			Assert.IsTrue(run.IsDefault);
			Assert.IsTrue(run.IsEnabled);

			Assert.IsFalse(FindAll<InfoBar>(view).Any(static bar => AutomationId(bar) == "ImportConversionNotice"), "No project file of TombIDE 1.x, no notice.");
		});
	}

	[TestMethod]
	public void AProjectFileOfTombIde1ShowsTheConversionNoticeAndMakesTheFormReadOnly()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			ImportProjectViewModel page = CreatePage(parts, legacyProjectFile: true);
			var view = new ImportProjectView { DataContext = page };

			_ = WpfTestHost.Render(view, 1200, 760, "import-project-notice");

			InfoBar notice = FindAll<InfoBar>(view).Single(static bar => AutomationId(bar) == "ImportConversionNotice");

			Assert.AreEqual(Visibility.Visible, notice.Visibility);
			StringAssert.Contains(notice.Message, "TombIDE.Shell.ImportProject.Notice.Body");
			Assert.AreEqual("TombIDE.Shell.ImportProject.Notice.Title", notice.Title);
			Assert.AreEqual(8, notice.Padding.Left, "The notice has 8 px padding at the left.");
			Assert.IsTrue(notice.ActualHeight > 40);
			Assert.IsFalse(page.CanEditProject);
			Assert.AreEqual("TombIDE.Shell.ImportProject.OpenButton(Tomb Engine)", FindAll<Button>(view).Single(static button => AutomationId(button) == "ImportRun").Content);
		});
	}
}
