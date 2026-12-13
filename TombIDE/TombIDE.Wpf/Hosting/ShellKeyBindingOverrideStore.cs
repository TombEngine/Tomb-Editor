using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.Settings.KeyBindings;
using NLog;
using NLog.Extensions.Logging;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Keys;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The store of the shortcut overrides of TombIDE: the shared store of the workbench (one turn on the file for the processes that write it, a merge with what the file holds then) plus the one-time
/// migrations of the TombIDE shortcut files (<see cref="KeyBindingMigrations"/>).
/// </summary>
public sealed class ShellKeyBindingOverrideStore : SharedKeyBindingOverrideStore
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	// The shared store logs through the interface of the framework; the log of TombIDE is NLog, so the store gets a logger of it.
	private static readonly NLogLoggerProvider s_loggerProvider = new();

	/// <summary>
	/// Creates the store.
	/// </summary>
	/// <param name="path">The full path of the override file; it is created on the first save.</param>
	public ShellKeyBindingOverrideStore(string path)
		: base(path, s_loggerProvider.CreateLogger(nameof(ShellKeyBindingOverrideStore)))
	{
	}

	/// <inheritdoc/>
	protected override async Task OnLoadedAsync(JsonKeyBindingOverrideStore store, KeyBindingOverrides loaded, CancellationToken cancellationToken)
	{
		// Takes F1 off the Quick Pick entries once per file (KeyBindingMigrations.QuickPickF1). The turn on the file is ours. A file that cannot be saved is used migrated in memory and tried again at the next load.
		if (KeyBindingMigrations.IsApplied(FilePath, KeyBindingMigrations.QuickPickF1))
			return;

		if (KeyBindingMigrations.RemoveQuickPickF1(loaded) && !await store.SaveAsync(loaded, cancellationToken).ConfigureAwait(false))
		{
			s_logger.Warn("The shortcut file {0} could not be saved after F1 was taken off the Quick Pick, so the migration runs again at the next load.", FilePath);

			return;
		}

		KeyBindingMigrations.MarkApplied(FilePath, KeyBindingMigrations.QuickPickF1);
	}
}
