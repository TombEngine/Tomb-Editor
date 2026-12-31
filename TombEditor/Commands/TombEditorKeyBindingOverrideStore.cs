#nullable enable

using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.Settings.KeyBindings;
using NLog;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Keys;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace TombEditor.Commands;

/// <summary>
/// The store of the key overrides of Tomb Editor: the shared store of the workbench (one turn on the file for the instances that write it, a merge with what the file holds then) plus the one-time
/// migrations of the file (<see cref="KeyBindingMigrations"/>).
/// </summary>
internal sealed class TombEditorKeyBindingOverrideStore : SharedKeyBindingOverrideStore
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Initializes a new instance of the <see cref="TombEditorKeyBindingOverrideStore"/> class.
    /// </summary>
    /// <param name="path">The full path of the override file; it is created on the first save.</param>
    /// <param name="logger">Receives the warnings about a file that is refused or cannot be written, or <see langword="null"/> for none.</param>
    public TombEditorKeyBindingOverrideStore(string path, ILogger? logger = null)
        : base(path, logger) { }

    /// <inheritdoc/>
    protected override async Task OnLoadedAsync(JsonKeyBindingOverrideStore store, KeyBindingOverrides loaded, CancellationToken cancellationToken)
    {
        // Gives the keys of the removed menu search to the command palette once per file. The turn on the file is ours. A file that cannot be saved is used migrated in memory and tried again at the next load.
        if (KeyBindingMigrations.IsApplied(FilePath, KeyBindingMigrations.MenuSearchToCommandPalette))
            return;

        if (KeyBindingMigrations.RenameMenuSearch(loaded) && !await store.SaveAsync(loaded, cancellationToken).ConfigureAwait(false))
        {
            s_logger.Warn("The file of the key bindings {0} could not be saved after the menu search was renamed, so the migration runs again at the next load.", FilePath);

            return;
        }

        KeyBindingMigrations.MarkApplied(FilePath, KeyBindingMigrations.MenuSearchToCommandPalette);
    }
}
