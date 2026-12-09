using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.OverrideEntries;
using Nickelony.Toolkit.Settings.KeyBindings;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Settings;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The store of the shortcut overrides of the shell (<c>ShellKeyBindings.json</c>) that two TombIDE processes can write. A save takes the turn on the file (<see cref="CrossProcessFileLock"/>),
/// reads the file as it is then, applies only what this process changed since it last read or wrote the overrides to that content, and writes the result, so a shortcut that the other process
/// rebound meanwhile is not taken back. A load takes the turn as well. The service of the key bindings keeps its own picture of the overrides; it learns of the other process's change when it loads the file again (the shortcut table does so when it opens).
/// </summary>
/// <remarks>
/// A file that cannot be read at all (not JSON, or of a version that is not read), or that cannot be opened now (another program holds it), leaves the default shortcuts in force and is left as it
/// is: every save is refused until a later load reads the file, as the store of the Toolkit does.
/// </remarks>
public sealed class SharedKeyBindingOverrideStore : IKeyBindingOverrideStore
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly string _path;

	private KeyBindingOverrides _baseline = new();

	/// <summary>
	/// Creates the store.
	/// </summary>
	/// <param name="path">The full path of the override file; it is created on the first save.</param>
	public SharedKeyBindingOverrideStore(string path)
		=> _path = path;

	/// <summary>Gets why the file was refused, or <see langword="null"/> while it is in use.</summary>
	public string? RejectionReason { get; private set; }

	/// <inheritdoc/>
	public async Task<KeyBindingOverrides> LoadAsync(CancellationToken cancellationToken = default)
	{
		try
		{
			// The read takes the turn on the file as a save does, so it never meets the file of another process half written.
			using IDisposable turn = await CrossProcessFileLock.AcquireAsync(_path, cancellationToken: cancellationToken).ConfigureAwait(false);
			JsonKeyBindingOverrideStore store = JsonKeyBindingOverrideStore.Create(_path);
			KeyBindingOverrides loaded = await store.LoadAsync(cancellationToken).ConfigureAwait(false);

			await MigrateAsync(store, loaded, cancellationToken).ConfigureAwait(false);

			_baseline = loaded.Clone();
			RejectionReason = null;

			return loaded;
		}
		catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
		{
			// The store of the Toolkit throws InvalidDataException for a file that is no override document and the I/O error of a file it cannot open now. The defaults apply and the file stays as it is.
			s_logger.Warn(exception, "The shortcut file {0} was refused, so the default shortcuts apply.", _path);

			RejectionReason = exception.Message;
			_baseline = new KeyBindingOverrides();

			return new KeyBindingOverrides();
		}
	}

	// Takes F1 off the Quick Pick entries once per file (KeyBindingMigrations.QuickPickF1). The turn on the file is ours. A file that cannot be saved is used migrated in memory and tried again at the next load.
	private async Task MigrateAsync(JsonKeyBindingOverrideStore store, KeyBindingOverrides loaded, CancellationToken cancellationToken)
	{
		if (KeyBindingMigrations.IsApplied(_path, KeyBindingMigrations.QuickPickF1))
			return;

		if (KeyBindingMigrations.RemoveQuickPickF1(loaded) && !await store.SaveAsync(loaded, cancellationToken).ConfigureAwait(false))
		{
			s_logger.Warn("The shortcut file {0} could not be saved after F1 was taken off the Quick Pick, so the migration runs again at the next load.", _path);

			return;
		}

		KeyBindingMigrations.MarkApplied(_path, KeyBindingMigrations.QuickPickF1);
	}

	/// <inheritdoc/>
	public async Task<bool> SaveAsync(KeyBindingOverrides snapshot, CancellationToken cancellationToken = default)
	{
		if (RejectionReason is not null)
			return false;

		try
		{
			using IDisposable turn = await CrossProcessFileLock.AcquireAsync(_path, cancellationToken: cancellationToken).ConfigureAwait(false);

			// The file is read again when the turn is ours, and what this process changed is applied to that.
			JsonKeyBindingOverrideStore store = JsonKeyBindingOverrideStore.Create(_path);
			KeyBindingOverrides fresh = await store.LoadAsync(cancellationToken).ConfigureAwait(false);
			KeyBindingOverrides merged = Merge(_baseline, snapshot, fresh);

			if (!await store.SaveAsync(merged, cancellationToken).ConfigureAwait(false))
				return false;

			_baseline = snapshot.Clone();

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
		{
			s_logger.Warn(exception, "The shortcut file {0} could not be written now.", _path);

			return false;
		}
	}

	/// <summary>
	/// Applies the change that a process made to the overrides it had read (<paramref name="baseline"/> to <paramref name="snapshot"/>) to the overrides that the file holds now.
	/// </summary>
	/// <param name="baseline">The overrides as this process last read or wrote them.</param>
	/// <param name="snapshot">The overrides that this process saves.</param>
	/// <param name="fresh">The overrides that the file holds now.</param>
	/// <returns>The overrides to write: the file's, with every command that this process changed taken from the snapshot, and nothing else touched.</returns>
	public static KeyBindingOverrides Merge(KeyBindingOverrides baseline, KeyBindingOverrides snapshot, KeyBindingOverrides fresh)
	{
		KeyBindingOverrides merged = fresh.Clone();
		IEnumerable<string> commands = baseline.Entries.Select(static entry => entry.CommandId).Concat(snapshot.Entries.Select(static entry => entry.CommandId)).Distinct(StringComparer.Ordinal);

		foreach (string command in commands)
		{
			KeyBindingOverrideEntry? before = Find(baseline, command);
			KeyBindingOverrideEntry? after = Find(snapshot, command);

			if (string.Equals(Describe(before), Describe(after), StringComparison.Ordinal))
				continue;

			_ = merged.Entries.RemoveAll(entry => string.Equals(entry.CommandId, command, StringComparison.Ordinal));

			if (after is not null)
				merged.Entries.Add(after.Clone());
		}

		return merged;
	}

	private static KeyBindingOverrideEntry? Find(KeyBindingOverrides overrides, string command)
		=> overrides.Entries.FirstOrDefault(entry => string.Equals(entry.CommandId, command, StringComparison.Ordinal));

	private static string Describe(KeyBindingOverrideEntry? entry)
		=> entry is null ? string.Empty : JsonSerializer.Serialize(entry);
}
