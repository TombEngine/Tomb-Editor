using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using static TombIDE.Wpf.Tests.Views.LevelViewTestSupport;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The shared rename dialog (plan step 5.4, design V06): it loads with the DarkUI theme, is 520 px wide, shows the name, the help line that becomes the error, and the section with the file
/// and the folder option. The pictures land in <see cref="WpfTestHost.RenderFolder"/>.
/// </summary>
[TestClass]
public class RenameDialogViewTests
{
	private static T? Find<T>(DependencyObject root, Func<T, bool>? where = null)
		where T : DependencyObject
	{
		int count = VisualTreeHelper.GetChildrenCount(root);

		for (int index = 0; index < count; index++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, index);

			if (child is T match && (where is null || where(match)))
				return match;

			if (Find(child, where) is { } deeper)
				return deeper;
		}

		return null;
	}

	private static string CreateFolder(string name)
	{
		string folder = Path.Combine(Path.GetTempPath(), "tombide-rename-view", Guid.NewGuid().ToString("N"), name);

		_ = Directory.CreateDirectory(folder);

		return Path.Combine(folder, name + ".trproj");
	}

	[TestMethod]
	public void ADialogWithASuffixShowsItAfterTheNameBoxAndOneWithoutShowsNothing()
	{
		WpfTestHost.Run(() =>
		{
			var launcher = new SuffixDialog(".exe");
			var view = new RenameDialogView { DataContext = launcher };

			_ = WpfTestHost.Render(view, 520, 200, "rename-dialog-suffix");

			TextBox name = Find<TextBox>(view) ?? throw new AssertFailedException("The name box.");
			TextBlock suffix = Find<TextBlock>(view, static block => AutomationId(block) == "RenameNameSuffix") ?? throw new AssertFailedException("The suffix.");

			Assert.AreEqual(".exe", suffix.Text);
			Assert.AreEqual(Visibility.Visible, suffix.Visibility);
			Assert.IsTrue(suffix.TranslatePoint(new Point(0, 0), view).X >= name.TranslatePoint(new Point(name.ActualWidth, 0), view).X - 0.5, ".exe follows the box.");

			var plain = new RenameDialogView { DataContext = new SuffixDialog(string.Empty) };

			_ = WpfTestHost.Render(plain, 520, 200, "rename-dialog-no-suffix");

			Assert.AreEqual(Visibility.Collapsed, Find<TextBlock>(plain, static block => AutomationId(block) == "RenameNameSuffix")!.Visibility);
		});
	}

	private sealed class SuffixDialog : RenameDialogViewModel
	{
		public SuffixDialog(string suffix)
			: base(EchoLocalizer.Create(), "Rename", "Play", "Help")
			=> NameSuffix = suffix;

		protected override string? ValidateName(string name)
			=> null;

		protected override void Refresh(string name, bool isValid)
		{ }
	}

	[TestMethod]
	public void TheDialogIs520PixelsWideWithTheNameBoxTheHelpAndTheFolderOption()
	{
		string file = CreateFolder("Sunken Archive");

		WpfTestHost.Run(() =>
		{
			var dialog = new ProjectRenameDialogViewModel(EchoLocalizer.Create(), "Sunken Archive", file);
			var view = new RenameDialogView { DataContext = dialog };

			dialog.Name = "Sunken Vault";

			_ = WpfTestHost.Render(view, 520, 300, "rename-dialog");

			Assert.AreEqual(520, view.ActualWidth);

			TextBox name = Find<TextBox>(view) ?? throw new AssertFailedException("The name box.");

			Assert.AreEqual("Sunken Vault", name.Text);

			CheckBox folder = Find<CheckBox>(view) ?? throw new AssertFailedException("The option to rename the folder.");

			Assert.IsTrue(folder.IsChecked == true, "The folder is named after the project, so the option is on.");
			Assert.IsTrue(folder.IsEnabled);
			Assert.IsTrue(view.DesiredSize.Height > 200, "The section is shown under the name box: " + view.DesiredSize.Height);
		});
	}

	[TestMethod]
	public void TheLevelDialogShowsTheFilesAndTheScriptSectionsAndTheReasonOfAnOptionThatCannotBeUsed()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(ProjectSessionViewModel _, LevelManagerPageViewModel page) = OpenLevelManager(parts, EngineIds.Ten);
			LevelRowViewModel external = page.List.Items.Single(static row => row.Level.IsExternal);
			var dialog = new LevelRenameDialogViewModel(EchoLocalizer.Create(), page.Session.Session.Project, external.Level, new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: false));
			var view = new RenameDialogView { DataContext = dialog };

			dialog.Name = "Night Observatory";

			_ = WpfTestHost.Render(view, 520, 420, "rename-level-dialog");

			Assert.AreEqual(520, view.ActualWidth);

			CheckBox[] options = [.. FindAll<CheckBox>(view)];

			Assert.AreEqual(2, options.Length, "The folder option and the script option.");
			Assert.IsTrue(options.All(static option => !option.IsEnabled), "An external level keeps its folder, and the language string is missing.");
			Assert.IsTrue(FindAll<TextBlock>(view).Any(static block => block.Text == "TombIDE.Shell.Rename.Level.FolderExternal"));
			Assert.IsTrue(FindAll<TextBlock>(view).Any(static block => block.Text == "TombIDE.Shell.Rename.Level.LanguageMissing(Harbor Vault)"));
			Assert.IsTrue(dialog.CanAccept, "The name alone can change.");
		});
	}

	[TestMethod]
	public void AnInvalidNameShowsTheErrorInPlaceOfTheHelpWithoutChangingTheHeight()
	{
		string file = CreateFolder("Sunken Archive");

		WpfTestHost.Run(() =>
		{
			var dialog = new ProjectRenameDialogViewModel(EchoLocalizer.Create(), "Sunken Archive", file);
			var view = new RenameDialogView { DataContext = dialog };

			dialog.Name = "Sunken Vault";

			_ = WpfTestHost.Render(view, 520, 300, "rename-dialog-valid");

			double validHeight = view.DesiredSize.Height;

			dialog.Name = "Engine";

			_ = WpfTestHost.Render(view, 520, 300, "rename-dialog-error");

			TextBlock error = Find<TextBlock>(view, static block => System.Windows.Automation.AutomationProperties.GetAutomationId(block) == "RenameError") ?? throw new AssertFailedException("The error line.");

			Assert.AreEqual(Visibility.Visible, ((FrameworkElement)error.Parent).Visibility, "The error line is shown.");
			Assert.AreEqual("TombIDE.Shell.Rename.Project.ErrorReserved(Engine)", error.Text);
			Assert.AreEqual(validHeight, view.DesiredSize.Height, "The dialog does not change its height while the user types.");
			Assert.IsFalse(dialog.CanAccept);
		});
	}
}
