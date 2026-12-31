#nullable enable

using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.OverrideEntries;
using NLog;
using System;
using System.IO;
using System.Linq;

namespace TombEditor.Commands;

/// <summary>
/// The one-time migrations of the file of the key bindings (<c>TombEditorKeyBindings.json</c>).
/// </summary>
/// <remarks>
/// <para>
/// The file holds only the overrides of the user, and an entry replaces all the default keys of its command. The menu search, whose command was called <c>SearchMenus</c>, is gone and the command
/// palette took its place; an entry that the file still holds under the old name would stay in the file for ever as an entry of a command that does not exist, and could block the key from being
/// bound to another command. The migration gives the keys of the user to the new command.
/// </para>
/// <para>
/// A migration runs once per file. The file of the overrides has no place for a note of its own, so a small file beside it (<c>TombEditorKeyBindings.json.migrations</c>) lists the migrations that were
/// applied. Without the note, an entry that the user later creates under the old name on purpose would be moved again. The note is written even when no file exists yet, so a fresh configuration folder
/// gets it at the first start.
/// </para>
/// </remarks>
internal static class KeyBindingMigrations
{
    /// <summary>The suffix of the file, beside the file of the key bindings, that lists the migrations applied to it.</summary>
    public const string NoteSuffix = ".migrations";

    /// <summary>The migration that renames the entry of the removed menu search to the entry of the command palette.</summary>
    public const string MenuSearchToCommandPalette = "menuSearchToCommandPalette";

    /// <summary>The name of the command of the removed menu search, which the command palette replaced.</summary>
    public const string MenuSearchCommandName = "SearchMenus";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Renames the entry of the removed menu search to the entry of the command palette.
    /// </summary>
    /// <param name="overrides">The overrides; they are changed in place.</param>
    /// <returns><see langword="true"/> when an entry was renamed or removed.</returns>
    /// <remarks>An entry that the command palette already has wins: it was made after the old one, so the old entry is dropped.</remarks>
    public static bool RenameMenuSearch(KeyBindingOverrides overrides)
    {
        KeyBindingOverrideEntry? old = overrides.Entries.FirstOrDefault(static entry => string.Equals(entry.CommandId, MenuSearchCommandName, StringComparison.Ordinal));

        if (old is null)
            return false;

        if (overrides.Entries.Any(static entry => string.Equals(entry.CommandId, CommandPaletteCommand.Name, StringComparison.Ordinal)))
            _ = overrides.Entries.Remove(old);
        else
            old.CommandId = CommandPaletteCommand.Name;

        return true;
    }

    /// <summary>
    /// Tells whether a migration was applied to the file of the key bindings.
    /// </summary>
    /// <param name="file">The full path of the file.</param>
    /// <param name="migration">The id of the migration.</param>
    /// <returns><see langword="true"/> when the note beside the file lists the migration.</returns>
    public static bool IsApplied(string file, string migration)
    {
        try
        {
            return File.Exists(file + NoteSuffix) && File.ReadLines(file + NoteSuffix).Any(line => string.Equals(line.Trim(), migration, StringComparison.Ordinal));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A note that cannot be read now is a migration that is not known to be done; it runs again, which only renames an entry that the user made under the old name since.
            s_logger.Warn(exception, "The migration note {0} cannot be read now.", file + NoteSuffix);

            return false;
        }
    }

    /// <summary>
    /// Records that a migration was applied to the file of the key bindings. A note that cannot be written is logged and does not stop the caller: the migration then runs again at the next start.
    /// </summary>
    /// <param name="file">The full path of the file.</param>
    /// <param name="migration">The id of the migration.</param>
    public static void MarkApplied(string file, string migration)
    {
        try
        {
            File.AppendAllText(file + NoteSuffix, migration + Environment.NewLine);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, "The migration note {0} could not be written, so the migration {1} runs again at the next start.", file + NoteSuffix, migration);
        }
    }
}
