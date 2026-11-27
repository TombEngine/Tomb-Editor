using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Rename;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;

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
