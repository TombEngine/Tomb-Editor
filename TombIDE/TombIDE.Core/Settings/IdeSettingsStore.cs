using Nickelony.Toolkit.AtomicFiles;
using NLog;
using System;
using System.IO;
using System.Text.Json;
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
/// The settings of the IDE in <c>IdeSettings.json</c> of the configuration folder, written atomically, and safe for two processes: a change takes the turn on the file (<see cref="CrossProcessFileLock"/>) and is applied to what the file holds then. A file that cannot be read is kept beside the new one as <c>.corrupt</c> and the
/// settings start from the defaults, so that a broken file never stops the IDE from starting.
/// </summary>
public sealed class IdeSettingsStore : IIdeSettingsStore
{
	/// <summary>The name of the file.</summary>
	public const string FileName = "IdeSettings.json";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private static readonly JsonSerializerOptions s_options = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

	private readonly string _file;
	private readonly AtomicFileWriter _writer = new();
	private readonly SemaphoreSlim _gate = new(1, 1);

	/// <summary>
	/// Creates the store.
	/// </summary>
	/// <param name="configDirectory">The configuration folder.</param>
	public IdeSettingsStore(string configDirectory)
		=> _file = Path.Combine(configDirectory, FileName);

	/// <inheritdoc/>
	public async Task<IdeSettings> LoadAsync(CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			return Read();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The file is there but cannot be read now: the defaults apply for the moment and the file is left as it is.
			s_logger.Warn(exception, "The settings file {0} cannot be read now; the defaults apply.", _file);

			return new IdeSettings();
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

			IdeSettings updated = change(Read());

			_ = Directory.CreateDirectory(Path.GetDirectoryName(_file) ?? string.Empty);
			AtomicWriteResult result = await _writer.WriteAsync(_file, JsonSerializer.SerializeToUtf8Bytes(updated, s_options), AtomicWriteOptions.Default, cancellationToken).ConfigureAwait(false);

			if (result.Outcome == AtomicWriteOutcome.Canceled)
				throw new OperationCanceledException(cancellationToken);

			if (result.Outcome != AtomicWriteOutcome.Written)
				throw new IOException("The settings file " + _file + " could not be written (" + result.Outcome + ").", result.Exception);

			return updated;
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	// A file that is not valid JSON is set aside and the defaults apply. A file that cannot be read now (in use, access denied) throws, so that a change is never written over it.
	private IdeSettings Read()
	{
		if (!File.Exists(_file))
			return new IdeSettings();

		string text = File.ReadAllText(_file);

		try
		{
			return JsonSerializer.Deserialize<IdeSettings>(text, s_options) ?? new IdeSettings();
		}
		catch (JsonException exception)
		{
			s_logger.Warn(exception, "The settings file {0} could not be read; the defaults apply.", _file);

			TryKeepCorrupt();

			return new IdeSettings();
		}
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
