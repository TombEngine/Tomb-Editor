using Nickelony.Toolkit.Settings;
using NLog;
using System;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Settings;

/// <summary>
/// Reads and changes the settings of the IDE.
/// </summary>
public interface IIdeSettingsStore
{
	/// <summary>
	/// Reads the settings. A file that is not there, that is not valid (it is set aside as <c>.corrupt</c>) or that cannot be read now gives the defaults.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>The settings.</returns>
	Task<IdeSettings> LoadAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Changes the settings: the file is read when this change has its turn, the change is applied to what it holds, and the result is written.
	/// </summary>
	/// <param name="change">Makes the new settings from the ones that the file holds.</param>
	/// <param name="cancellationToken">A token that cancels the wait before the file is written.</param>
	/// <returns>The settings that the file holds now.</returns>
	/// <exception cref="IOException">The file cannot be read or written now; it is left as it is.</exception>
	Task<IdeSettings> UpdateAsync(Func<IdeSettings, IdeSettings> change, CancellationToken cancellationToken = default);
}

/// <summary>
/// The settings of the IDE in <c>IdeSettings.json</c> of the configuration folder, over <see cref="JsonSettingsStore{T}"/> of the Toolkit (the parse, the defaults and the atomic write), and safe for two
/// processes: a change takes the turn on the file (<see cref="CrossProcessFileLock"/>) and is applied to what the file holds then.
/// </summary>
/// <remarks>
/// The rule for a file that cannot be read is the one of the IDE, not the one of the store of the Toolkit (which keeps such a file where it is and refuses every save until it reads): only a
/// file that is not valid settings JSON is set aside as <c>.corrupt</c>, the settings start from the defaults, and a broken file never stops the IDE from starting; a file that cannot be
/// read now (in use, access denied) is transient: the defaults apply for the moment, a change throws, and the file is left as it is.
/// </remarks>
public sealed class IdeSettingsStore : IIdeSettingsStore
{
	/// <summary>The name of the file.</summary>
	public const string FileName = "IdeSettings.json";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private static readonly JsonSerializerOptions s_options = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

	private readonly string _file;
	private readonly JsonSettingsStore<IdeSettings> _store;
	private readonly SemaphoreSlim _gate = new(1, 1);

	/// <summary>
	/// Creates the store.
	/// </summary>
	/// <param name="configDirectory">The configuration folder.</param>
	public IdeSettingsStore(string configDirectory)
	{
		_file = Path.Combine(configDirectory, FileName);
		_store = new JsonSettingsStore<IdeSettings>(_file, (JsonTypeInfo<IdeSettings>)s_options.GetTypeInfo(typeof(IdeSettings)), static () => new IdeSettings());
	}

	/// <inheritdoc/>
	public async Task<IdeSettings> LoadAsync(CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			JsonSettingsLoadResult<IdeSettings> load = await ReadAsync(cancellationToken).ConfigureAwait(false);

			// The file is there but cannot be read now: the defaults apply for the moment and the file is left as it is.
			if (load.Outcome is JsonSettingsLoadOutcome.Rejected or JsonSettingsLoadOutcome.Failed)
				s_logger.Warn(load.Exception, "The settings file {0} cannot be read now; the defaults apply.", _file);

			return load.Value;
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	/// <inheritdoc/>
	public async Task<IdeSettings> UpdateAsync(Func<IdeSettings, IdeSettings> change, CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			// The other TombIDE may change the settings at the same moment: the turn is taken first, so that the change is applied to the file as it is when the turn is mine.
			using IDisposable processTurn = await CrossProcessFileLock.AcquireAsync(_file, cancellationToken: cancellationToken).ConfigureAwait(false);

			JsonSettingsLoadResult<IdeSettings> load = await ReadAsync(cancellationToken).ConfigureAwait(false);

			// A change is never written over a file that cannot be read now.
			if (load.Outcome is JsonSettingsLoadOutcome.Rejected or JsonSettingsLoadOutcome.Failed)
				Rethrow(load.Exception, "The settings file " + _file + " cannot be read now.");

			IdeSettings updated = change(load.Value);
			JsonSettingsSaveResult result = await _store.SaveAsync(updated, cancellationToken).ConfigureAwait(false);

			switch (result.Outcome)
			{
				case JsonSettingsSaveOutcome.Saved:
				case JsonSettingsSaveOutcome.Merged:
					return updated;
				case JsonSettingsSaveOutcome.Canceled:
					throw new OperationCanceledException(cancellationToken);
				case JsonSettingsSaveOutcome.PublishStateUnknown:
					return await ConfirmPublishAsync(updated, result, cancellationToken).ConfigureAwait(false);
				default:
					throw new IOException("The settings file " + _file + " could not be written (" + result.Outcome + ").", result.Exception);
			}
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	// Reads the file through the store. A file that is not valid settings JSON is set aside and the defaults apply (the outcome is then Missing); a file that cannot be read now (in use, access
	// denied) is a failed load, with its I/O error, and is never set aside or written over.
	private async Task<JsonSettingsLoadResult<IdeSettings>> ReadAsync(CancellationToken cancellationToken)
	{
		JsonSettingsLoadResult<IdeSettings> load = await _store.LoadAsync(cancellationToken).ConfigureAwait(false);

		if (load.Outcome == JsonSettingsLoadOutcome.Canceled)
			throw new OperationCanceledException(cancellationToken);

		if (load.Outcome != JsonSettingsLoadOutcome.Rejected)
			return load;

		s_logger.Warn(load.Exception, "The settings file {0} could not be read ({1}); the defaults apply.", _file, load.RejectionReason);

		TryKeepCorrupt();

		return await _store.LoadAsync(cancellationToken).ConfigureAwait(false);
	}

	// The final replace of the file raised an error that does not say whether it took effect, so the file holds the new settings or the old ones. The file is read to find out, which also brings the store
	// level with the file, and the change counts as saved only when the file holds it.
	internal async Task<IdeSettings> ConfirmPublishAsync(IdeSettings updated, JsonSettingsSaveResult result, CancellationToken cancellationToken)
	{
		JsonSettingsLoadResult<IdeSettings> reloaded = await _store.ReloadAsync(cancellationToken).ConfigureAwait(false);

		if (reloaded.Outcome == JsonSettingsLoadOutcome.Canceled)
			throw new OperationCanceledException(cancellationToken);

		if (reloaded.Outcome == JsonSettingsLoadOutcome.Read && AreSame(reloaded.Value, updated))
			return updated;

		throw new IOException("The settings file " + _file + " could not be written (" + result.Outcome + "): it does not hold the change.", result.Exception);
	}

	// The record compares its list by reference, so the list is compared by its items.
	private static bool AreSame(IdeSettings first, IdeSettings second)
	{
		if (first with { SidebarShortcuts = null } != second with { SidebarShortcuts = null })
			return false;

		return first.SidebarShortcuts is null
			? second.SidebarShortcuts is null
			: second.SidebarShortcuts is not null && first.SidebarShortcuts.SequenceEqual(second.SidebarShortcuts, StringComparer.Ordinal);
	}

	// The callers catch IOException and UnauthorizedAccessException: an I/O error keeps its type, and anything else (a file that is not valid JSON and could not be set aside) becomes an
	// IOException with the cause inside, so that the change is refused like any other file that cannot be read now.
	private static void Rethrow(Exception? exception, string message)
	{
		if (exception is IOException or UnauthorizedAccessException)
			ExceptionDispatchInfo.Capture(exception).Throw();

		throw new IOException(message, exception);
	}

	private void TryKeepCorrupt()
	{
		try
		{
			File.Move(_file, _file + ".corrupt", overwrite: true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The unreadable settings file could not be set aside.");
		}
	}
}
