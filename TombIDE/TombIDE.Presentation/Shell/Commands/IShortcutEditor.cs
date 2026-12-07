using System.ComponentModel;
using System.Threading.Tasks;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// Opens the one shortcut table of TombIDE (F47): the commands of the shell and of the Scripting Studio with their keys, with a project open or not. The WPF layer implements it, because the
/// table and the key bindings of the Studio live there.
/// </summary>
public interface IShortcutEditor
{
	/// <summary>
	/// Shows the table as a dialog and waits until it is closed.
	/// </summary>
	/// <param name="owner">The view model of the window that owns the dialog.</param>
	/// <param name="commands">The commands of the shell, with their titles and groups.</param>
	/// <returns>A task that ends when the dialog closed.</returns>
	Task ShowAsync(INotifyPropertyChanged owner, ShellCommandCatalog commands);
}
