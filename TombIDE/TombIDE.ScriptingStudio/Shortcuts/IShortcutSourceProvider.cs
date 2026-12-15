using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Shortcuts;

/// <summary>
/// The shortcut table of the host of the Scripting Studio (F47): a host that has keys of its own (the shell of TombIDE) gives the sources of its whole table, the keys of the Studio included,
/// so the keyboard page of the Options window lists the same table as the host's Keyboard Shortcuts dialog.
/// </summary>
public interface IShortcutSourceProvider
{
	/// <summary>
	/// Gets the sources of the table.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait for the key bindings.</param>
	/// <returns>The sources, in the order of the table.</returns>
	Task<IReadOnlyList<IShortcutSource>> GetSourcesAsync(CancellationToken cancellationToken);
}
