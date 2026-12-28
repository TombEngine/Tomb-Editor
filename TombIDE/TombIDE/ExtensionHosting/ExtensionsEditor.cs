using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using TombIDE.Presentation.Shell.Commands;
using TombLib.Workbench.Wpf.Extensions;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Opens the dialog of the extensions from Help > Extensions.
/// </summary>
/// <param name="createPage">Makes the page. The extensions know the shell, which opens the dialog, so the page is no dependency of this object.</param>
/// <param name="settings">Keeps what the user chooses.</param>
/// <param name="dialogs">The dialog service.</param>
/// <param name="text">The texts of the shell.</param>
public sealed class ExtensionsEditor(Func<ExtensionsViewModel> createPage, TombIdeExtensionSettings settings, IDialogService dialogs, Localizer text) : IExtensionsEditor
{
	/// <inheritdoc/>
	public Task ShowAsync(INotifyPropertyChanged owner)
		=> dialogs.ShowDialogAsync(owner, new ExtensionsDialogViewModel(createPage(), settings, text), DialogOptions.Default);
}
