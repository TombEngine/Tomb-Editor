using System.Windows;
using System.Windows.Controls;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using static TombIDE.Wpf.Tests.Views.LevelViewTestSupport;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The New Level and Import Level pages and the Script section that they share (plan step 6.3, design V13, V14, R9): the XAML loads with the DarkUI theme on an STA thread, the form has the 148 px
/// label column, the Script section shares its value column, the section follows the engine, and the footer has Cancel and the primary button. The pictures land in <see cref="WpfTestHost.RenderFolder"/>.
/// </summary>
[TestClass]
public class LevelPagesViewTests
{
	[TestMethod]
	public void TheNewLevelPageHasTheLabelColumnTheScriptSectionAndTheFooter()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(ProjectSessionViewModel session, LevelManagerPageViewModel levels) = OpenLevelManager(parts);

			levels.List.CreateCommand.Execute(null);

			var page = (NewLevelPageViewModel)session.CurrentPage!;
			var view = new NewLevelView { DataContext = page };

			_ = WpfTestHost.Render(view, 1280, 800, "level-new");

			FooterLayout.AssertCancelLeftAndTheOthersRight(view, "LevelCancel", "LevelCreate");

			TextBox name = ById<TextBox>(view, "LevelName");
			TextBox dataName = ById<TextBox>(view, "LevelDataName");
			TextBox ambient = ById<TextBox>(view, "ScriptAmbient");
			TextBlock label = FindAll<TextBlock>(view).First(static block => block.Text == "Level name:");

			Assert.AreEqual("New Level", name.Text);
			Assert.AreEqual("New_Level", dataName.Text);
			Assert.IsTrue(dataName.IsReadOnly, "The derived name is read only.");
			Assert.AreEqual(200, dataName.ActualWidth, 0.5);
			Assert.AreEqual(148, name.TranslatePoint(new Point(0, 0), view).X - label.TranslatePoint(new Point(0, 0), view).X, 0.5, "The label column is 148 px.");
			Assert.AreEqual(name.TranslatePoint(new Point(0, 0), view).X, ambient.TranslatePoint(new Point(0, 0), view).X, 0.5, "The Script section uses the same value column.");
			Assert.AreEqual(80, ambient.ActualWidth, 0.5);
			Assert.AreEqual("110", ambient.Text);

			Button create = ById<Button>(view, "LevelCreate");

			Assert.IsTrue(create.IsDefault);
			Assert.IsTrue(create.IsEnabled);
			Assert.AreEqual("TombIDE.Shell.LevelManager.Script.GenerateLua", ById<CheckBox>(view, "ScriptGenerate").Content);
			Assert.AreEqual(Visibility.Visible, ((StackPanel)ById<CheckBox>(view, "ScriptHorizon").Parent).Visibility, "Tomb Engine has the horizon option.");

			page.LevelName = "Moss Garden";

			Assert.IsFalse(create.IsEnabled, "Create waits for a valid name.");
		});
	}

	[TestMethod]
	public void TheReducedScriptSectionHasNoHorizonAndTheImportPageHasTheModes()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(ProjectSessionViewModel session, LevelManagerPageViewModel _) = OpenLevelManager(parts, EngineIds.Tr2x);

			string folder = Path.Combine(Path.GetDirectoryName(session.Session.Project.Root)!, "Elsewhere", "Glass Observatory");

			_ = Directory.CreateDirectory(folder);
			File.WriteAllText(Path.Combine(folder, "Glass Observatory.prj2"), "level project");
			File.WriteAllText(Path.Combine(folder, "Glass Observatory night.prj2"), "level project");
			File.WriteAllText(Path.Combine(folder, "Glass Observatory.backup.prj2"), "level project");

			session.NavigateTo(ShellPageIds.ImportLevel, Path.Combine(folder, "Glass Observatory.prj2"));

			var page = (ImportLevelPageViewModel)session.CurrentPage!;
			var view = new ImportLevelView { DataContext = page };

			_ = WpfTestHost.Render(view, 1280, 800, "level-import");

			FooterLayout.AssertCancelLeftAndTheOthersRight(view, "LevelCancel", "LevelImport");

			Assert.AreEqual(Visibility.Collapsed, ((StackPanel)ById<CheckBox>(view, "ScriptHorizon").Parent).Visibility, "An engine without the horizon option has no such row.");
			Assert.IsTrue(ById<RadioButton>(view, "ImportModeSelected").IsChecked);
			Assert.AreEqual(3, ById<ItemsControl>(view, "ImportFiles").Items.Count);
			Assert.AreEqual(Visibility.Collapsed, ById<CheckBox>(view, "ImportUpdateSettings").Visibility, "The game settings box belongs to the mode that keeps the folder in place.");
			Assert.AreEqual(Path.Combine(folder, "Glass Observatory.prj2"), ById<TextBlock>(view, "ImportSource").Text);

			page.KeepInPlace = true;

			Assert.AreEqual(Visibility.Visible, ById<CheckBox>(view, "ImportUpdateSettings").Visibility);
		});
	}
}
