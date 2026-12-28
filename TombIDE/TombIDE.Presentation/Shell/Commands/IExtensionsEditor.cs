using System.ComponentModel;
using System.Threading.Tasks;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// Opens the dialog of the extensions of TombIDE: which ones are turned on, and their options. They add commands to TombIDE itself; the plugins of a project are part of its game and have a page of
/// their own. The WPF layer implements it, because the page is shared with the other programs of the suite.
/// </summary>
public interface IExtensionsEditor
{
	/// <summary>
	/// Shows the dialog and waits until it is closed.
	/// </summary>
	/// <param name="owner">The view model of the window that owns the dialog.</param>
	/// <returns>A task that ends when the dialog closed.</returns>
	Task ShowAsync(INotifyPropertyChanged owner);
}
