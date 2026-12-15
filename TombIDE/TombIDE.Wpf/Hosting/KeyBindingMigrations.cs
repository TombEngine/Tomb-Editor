using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.OverrideEntries;
using NLog;
using System;
using System.IO;
using System.Linq;
using TombIDE.Presentation.Shell.Commands;
using TombLib.Workbench.Palette;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The one-time migrations of the shortcut files (<c>ShellKeyBindings.json</c> and <c>ScriptingStudioKeyBindings.json</c>).
/// </summary>
/// <remarks>
/// <para>
/// A shortcut file holds only the overrides of the user: an entry replaces all the default keys of its command, and a command without an entry follows the defaults. A change of a default key
/// therefore needs no migration, except where an old default was saved into an entry (a command that gained a second key, a key that was taken over from the command). That entry keeps the old
/// default for ever, so the new owner of the key would never get it.
/// </para>
/// <para>
/// A migration runs once per file. The file of the overrides has no place for a note of its own, so a small file beside it (<c>name.json.migrations</c>) lists the migrations that were applied. Without
/// the note, a key that the user later chooses on purpose would look like the old default and be removed again.
/// </para>
/// <para>
/// The note is written even when no shortcut file exists yet, so a fresh configuration folder gets it at the first start. A shortcut file restored from a backup older than the note is not migrated
/// again, so an old default it holds (F1 on the Quick Pick) stays until the user changes it.
/// </para>
/// </remarks>
public static class KeyBindingMigrations
{
	/// <summary>The suffix of the file, beside the shortcut file, that lists the migrations applied to it.</summary>
	public const string NoteSuffix = ".migrations";

	/// <summary>
	/// The migration that takes F1 off the Quick Pick (owner round 6, F101): F1 is "Type first available ID" in the script editor again, so an F1 that a command of the Quick Pick holds only
	/// because it was a default of that command is removed.
	/// </summary>
	public const string QuickPickF1 = "quickPickF1";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	// The command of the Quick Pick in the shell and in the studio; both had F1 as their second default key.
	private static readonly string[] s_quickPickCommands = [ShellCommandIds.ShowAllCommands, PaletteModes.Commands.CommandId];

	/// <summary>
	/// Removes F1 from the entries of the Quick Pick commands of the overrides.
	/// </summary>
	/// <param name="overrides">The overrides; they are changed in place.</param>
	/// <returns><see langword="true"/> when an entry changed or was removed.</returns>
	/// <remarks>
	/// An entry that is left with no key is removed, so the command follows its defaults (Ctrl+Shift+P). A chord that starts with F1 is not touched: only the single key F1 was a default.
	/// </remarks>
	internal static bool RemoveQuickPickF1(KeyBindingOverrides overrides)
	{
		bool changed = false;

		foreach (KeyBindingOverrideEntry entry in overrides.Entries.Where(static entry => s_quickPickCommands.Contains(entry.CommandId, StringComparer.Ordinal)).ToArray())
		{
			if (entry.Bindings.RemoveAll(IsF1) == 0)
				continue;

			changed = true;

			if (entry.Bindings.Count == 0)
				_ = overrides.Entries.Remove(entry);
		}

		return changed;
	}

	/// <summary>
	/// Tells whether a migration was applied to a shortcut file.
	/// </summary>
	/// <param name="file">The full path of the shortcut file.</param>
	/// <param name="migration">The id of the migration.</param>
	/// <returns><see langword="true"/> when the note beside the file lists the migration.</returns>
	internal static bool IsApplied(string file, string migration)
	{
		try
		{
			return File.Exists(file + NoteSuffix) && File.ReadLines(file + NoteSuffix).Any(line => string.Equals(line.Trim(), migration, StringComparison.Ordinal));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A note that cannot be read now is a migration that is not known to be done; it runs again, which only removes an F1 that the user chose since.
			s_logger.Warn(exception, "The migration note {0} cannot be read now.", file + NoteSuffix);

			return false;
		}
	}

	/// <summary>
	/// Records that a migration was applied to a shortcut file. A note that cannot be written is logged and does not stop the caller: the migration then runs again at the next start.
	/// </summary>
	/// <param name="file">The full path of the shortcut file.</param>
	/// <param name="migration">The id of the migration.</param>
	internal static void MarkApplied(string file, string migration)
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

	// A single key F1 with no modifier, by character or by position; a binding of a chord is more than one stroke and is no default.
	private static bool IsF1(KeyBindingOverrideChord binding)
		=> binding.Strokes is [{ KeyName: "F1" or "[F1]" } stroke] && IsNoModifier(stroke.Modifiers);

	// The version before the names stores the flag number, where 0 is none.
	private static bool IsNoModifier(string modifiers)
		=> string.IsNullOrWhiteSpace(modifiers) || modifiers.Trim() is "0" or "None";
}
