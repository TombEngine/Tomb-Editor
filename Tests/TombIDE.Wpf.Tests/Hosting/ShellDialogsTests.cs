using System.Runtime.CompilerServices;
using TombIDE.Presentation.Rename;
using TombIDE.Wpf.Hosting;
using TombIDE.Wpf.Tests.Infrastructure;
using TombLib.WPF.Dialogs;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// The dialogs of the new TombIDE (plan step 8.2f): every dialog view model of the presentation layer and of the WPF layer (the shortcut table, F47) has a view, so that a dialog that a page asks for opens. Rename Launcher had none, and the
/// dialog service answered "DataTemplate.DataType cannot be type Object" in the real exe.
/// </summary>
[TestClass]
public class ShellDialogsTests
{
	[TestMethod]
	public void EveryDialogViewModelOfThePresentationAndWpfLayersHasAView()
	{
		WpfTestHost.Run(() =>
		{
			var catalog = new DialogCatalog();

			ShellDialogs.Register(catalog);

			Type[] dialogs =
			[
				.. typeof(RenameDialogViewModel).Assembly.GetTypes().Where(static type => !type.IsAbstract && IsDialogViewModel(type)),
				.. typeof(ShellDialogs).Assembly.GetTypes().Where(static type => !type.IsAbstract && IsDialogViewModel(type))
			];

			Assert.IsTrue(dialogs.Length >= 5, "The scan finds the dialogs: " + string.Join(", ", dialogs.Select(static type => type.Name)));

			foreach (Type dialog in dialogs)
			{
				object viewModel = RuntimeHelpers.GetUninitializedObject(dialog);

				Assert.IsNotNull(catalog.Locator.Locate(viewModel), dialog.Name + " has a view.");
			}
		});
	}

	private static bool IsDialogViewModel(Type type)
	{
		for (Type? current = type.BaseType; current is not null; current = current.BaseType)
		{
			if (current.IsGenericType && current.GetGenericTypeDefinition().Name.StartsWith("DialogViewModelBase", StringComparison.Ordinal))
				return true;
		}

		return false;
	}
}
