using Nickelony.Toolkit.AtomicFiles;
using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Serialization;
using TombIDE.Core.Settings;

namespace TombIDE.Core.Recents;

/// <summary>
/// The list of projects in <c>TombIDEProjects.xml</c> (plan step 4.5; safe for two processes since the app-wide stores step: every change takes the turn on the file, reads the list as it
/// is then, and applies the change to that, so the other process never loses an entry). The file is what the old IDE writes: a list of project file paths, in the XML of a serialized list of
/// strings, so an old release can read what this one writes. The time of the last opening is not part of that format; it is kept beside the list, in a small JSON file.
/// </summary>
public sealed class RecentProjectsStore : IRecentProjectsStore
{
	/// <summary>The name of the file that holds the list.</summary>
	public const string FileName = "TombIDEProjects.xml";

	/// <summary>The name of the file that holds the times of the last opening.</summary>
	public const string TimesFileName = "TombIDEProjects.opened.json";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private static readonly XmlSerializer s_serializer = new(typeof(List<string>));

	private readonly string _listFile;
	private readonly string _timesFile;
	private readonly AtomicFileWriter _writer = new();
	private readonly SemaphoreSlim _gate = new(1, 1);

	/// <summary>
	/// Creates the store.
	/// </summary>
	/// <param name="configDirectory">The folder that holds the list: the configuration folder of the IDE, or the folder that the command line names.</param>
	public RecentProjectsStore(string configDirectory)
	{
		_listFile = Path.Combine(configDirectory, FileName);
		_timesFile = Path.Combine(configDirectory, TimesFileName);
	}

	/// <inheritdoc/>
	public event EventHandler? Changed;

	/// <summary>The path of the file that holds the list.</summary>
	public string ListFile => _listFile;

	/// <inheritdoc/>
	public async Task<IReadOnlyList<RecentProject>> LoadAsync(CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			Dictionary<string, DateTime> times = ReadTimes(forChange: false);

			return [.. ReadPaths().Select(path => ToEntry(path, times))];
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The list is there but cannot be read now (another program has it, or access is denied): it is shown empty and left as it is.
			s_logger.Warn(exception, "The list of projects {0} cannot be read now.", _listFile);

			return [];
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	/// <inheritdoc/>
	public async Task<RecentAddResult> AddAsync(string projectFile, CancellationToken cancellationToken = default)
	{
		string file = Path.GetFullPath(projectFile);

		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			// The other TombIDE may change the list at the same moment: the turn is taken first, and the list is read when the turn is mine.
			using IDisposable processTurn = await CrossProcessFileLock.AcquireAsync(_listFile, cancellationToken: cancellationToken).ConfigureAwait(false);

			List<string> paths = ReadPaths();
			Dictionary<string, DateTime> times = ReadTimes(forChange: true);

			if (FindFolder(paths, file) is { } existing)
				return new RecentAddResult(Added: false, ToEntry(paths[existing], times));

			paths.Add(file);

			await WriteListAsync(paths, cancellationToken).ConfigureAwait(false);
			RaiseChanged();

			return new RecentAddResult(Added: true, ToEntry(file, times));
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	/// <inheritdoc/>
	public async Task<RecentProject> RecordOpenedAsync(string projectFile, CancellationToken cancellationToken = default)
	{
		string file = Path.GetFullPath(projectFile);

		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			// The other TombIDE may change the list at the same moment: the turn is taken first, and the list is read when the turn is mine.
			using IDisposable processTurn = await CrossProcessFileLock.AcquireAsync(_listFile, cancellationToken: cancellationToken).ConfigureAwait(false);

			List<string> paths = ReadPaths();
			Dictionary<string, DateTime> times = ReadTimes(forChange: true);
			int? index = FindFolder(paths, file);

			if (index is null)
			{
				paths.Add(file);
				await WriteListAsync(paths, cancellationToken).ConfigureAwait(false);
			}
			else if (!string.Equals(paths[index.Value], file, StringComparison.Ordinal))
			{
				// The folder is on the list with another file: the project file was renamed or migrated, and this is the file that opens.
				_ = times.Remove(paths[index.Value]);
				paths[index.Value] = file;
				await WriteListAsync(paths, cancellationToken).ConfigureAwait(false);
			}

			times[file] = DateTime.UtcNow;
			await WriteTimesAsync(times, paths, cancellationToken).ConfigureAwait(false);
			RaiseChanged();

			return ToEntry(file, times);
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	/// <inheritdoc/>
	public async Task<RecentProject?> ReplaceAsync(string oldProjectFile, string newProjectFile, CancellationToken cancellationToken = default)
	{
		string oldFile = Path.GetFullPath(oldProjectFile);
		string newFile = Path.GetFullPath(newProjectFile);

		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			// The other TombIDE may change the list at the same moment: the turn is taken first, and the list is read when the turn is mine.
			using IDisposable processTurn = await CrossProcessFileLock.AcquireAsync(_listFile, cancellationToken: cancellationToken).ConfigureAwait(false);

			List<string> paths = ReadPaths();
			Dictionary<string, DateTime> times = ReadTimes(forChange: true);
			int index = paths.FindIndex(path => FolderPaths.IsSame(path, oldFile));

			if (index < 0)
				return null;

			if (FindFolder(paths, newFile) is { } other && other != index)
			{
				// The project is on the list already, under the new place: the old entry only goes.
				string kept = paths[other];

				_ = times.Remove(paths[index]);
				paths.RemoveAt(index);
				await WriteListAsync(paths, cancellationToken).ConfigureAwait(false);
				await WriteTimesAsync(times, paths, cancellationToken).ConfigureAwait(false);
				RaiseChanged();

				return ToEntry(kept, times);
			}

			if (times.Remove(paths[index], out DateTime opened))
				times[newFile] = opened;

			paths[index] = newFile;
			await WriteListAsync(paths, cancellationToken).ConfigureAwait(false);
			await WriteTimesAsync(times, paths, cancellationToken).ConfigureAwait(false);
			RaiseChanged();

			return ToEntry(newFile, times);
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	/// <inheritdoc/>
	public async Task<bool> RemoveAsync(string projectFile, CancellationToken cancellationToken = default)
	{
		string file = Path.GetFullPath(projectFile);

		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			// The other TombIDE may change the list at the same moment: the turn is taken first, and the list is read when the turn is mine.
			using IDisposable processTurn = await CrossProcessFileLock.AcquireAsync(_listFile, cancellationToken: cancellationToken).ConfigureAwait(false);

			List<string> paths = ReadPaths();

			if (paths.RemoveAll(path => FolderPaths.IsSame(path, file)) == 0)
				return false;

			await WriteListAsync(paths, cancellationToken).ConfigureAwait(false);
			await WriteTimesAsync(ReadTimes(forChange: true), paths, cancellationToken).ConfigureAwait(false);
			RaiseChanged();

			return true;
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	/// <inheritdoc/>
	public async Task<bool> RestoreAsync(RecentProject entry, int index, CancellationToken cancellationToken = default)
	{
		string file = Path.GetFullPath(entry.ProjectFile);

		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			// The other TombIDE may change the list at the same moment: the turn is taken first, and the list is read when the turn is mine.
			using IDisposable processTurn = await CrossProcessFileLock.AcquireAsync(_listFile, cancellationToken: cancellationToken).ConfigureAwait(false);

			List<string> paths = ReadPaths();

			if (FindFolder(paths, file) is not null)
				return false;

			Dictionary<string, DateTime> times = ReadTimes(forChange: true);

			paths.Insert(Math.Clamp(index, 0, paths.Count), file);

			if (entry.LastOpenedUtc is { } opened)
				times[file] = opened;

			await WriteListAsync(paths, cancellationToken).ConfigureAwait(false);
			await WriteTimesAsync(times, paths, cancellationToken).ConfigureAwait(false);
			RaiseChanged();

			return true;
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	/// <inheritdoc/>
	public async Task<bool> MoveAsync(string projectFile, int offset, CancellationToken cancellationToken = default)
	{
		string file = Path.GetFullPath(projectFile);

		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			// The other TombIDE may change the list at the same moment: the turn is taken first, and the list is read when the turn is mine.
			using IDisposable processTurn = await CrossProcessFileLock.AcquireAsync(_listFile, cancellationToken: cancellationToken).ConfigureAwait(false);

			List<string> paths = ReadPaths();
			int index = paths.FindIndex(path => FolderPaths.IsSame(path, file));

			if (index < 0)
				return false;

			int target = Math.Clamp(index + offset, 0, paths.Count - 1);

			if (target == index)
				return false;

			string entry = paths[index];

			paths.RemoveAt(index);
			paths.Insert(target, entry);

			await WriteListAsync(paths, cancellationToken).ConfigureAwait(false);
			RaiseChanged();

			return true;
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	private void RaiseChanged()
	{
		try
		{
			Changed?.Invoke(this, EventArgs.Empty);
		}
		catch (Exception exception)
		{
			// The list is written; a handler that fails must not turn that into a failed change.
			s_logger.Error(exception, "A handler of the change of the list of projects failed.");
		}
	}

	// The rule of the old IDE: a project is told by its folder, without regard to case.
	private static int? FindFolder(List<string> paths, string file)
	{
		string folder = Path.GetDirectoryName(file) ?? string.Empty;
		int index = paths.FindIndex(path => string.Equals(Path.GetDirectoryName(path) ?? string.Empty, folder, StringComparison.OrdinalIgnoreCase));

		return index < 0 ? null : index;
	}

	private static RecentProject ToEntry(string path, Dictionary<string, DateTime> times)
		=> new(path, times.TryGetValue(path, out DateTime opened) ? opened : null);

	// The paths of the list. A project that two entries name (the same folder) is one entry: the first of them counts, as the entry that the old IDE selected.
	// A list that is not a list (damaged XML) is kept as .corrupt and starts empty. A list that cannot be read now (in use, access denied) throws, so that no change is written
	// over the entries that could not be read.
	private List<string> ReadPaths()
	{
		if (!File.Exists(_listFile))
			return [];

		List<string> stored;

		try
		{
			// No write share: the old IDE writes the list in place (truncate, then write), so a list that it is writing is a sharing violation (in use, read again later), never a
			// half-written list that would be taken for a damaged one and replaced.
			using var stream = new FileStream(_listFile, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
			using var reader = XmlReader.Create(stream);

			stored = s_serializer.Deserialize(reader) as List<string> ?? [];
		}
		catch (Exception exception) when (exception is InvalidOperationException or XmlException)
		{
			s_logger.Warn(exception, "The list of projects {0} cannot be read; it is kept as .corrupt and the list starts empty.", _listFile);
			KeepCorruptFile(_listFile);

			return [];
		}

		var paths = new List<string>();

		foreach (string path in stored.Where(static path => !string.IsNullOrWhiteSpace(path)))
		{
			if (TryGetFullPath(path.Trim()) is { } full && FindFolder(paths, full) is null)
				paths.Add(full);
		}

		return paths;
	}

	private static string? TryGetFullPath(string path)
	{
		try
		{
			return Path.GetFullPath(path);
		}
		catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
		{
			s_logger.Warn(exception, "The entry {0} of the list of projects is not a path and is skipped.", path);

			return null;
		}
	}

	// The times of the last opening. A file that is not valid JSON gives no times (they only order the start page). A file that cannot be read now (in use, access denied) gives no times
	// for the start page, but throws for a change (forChange), so that the times of every other project are not written away with it.
	private Dictionary<string, DateTime> ReadTimes(bool forChange)
	{
		var times = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

		if (!File.Exists(_timesFile))
			return times;

		try
		{
			using var stream = new FileStream(_timesFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			Dictionary<string, string>? stored = JsonSerializer.Deserialize<Dictionary<string, string>>(stream);

			foreach ((string path, string text) in stored ?? [])
			{
				if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime opened))
					times[path] = opened;
			}
		}
		catch (Exception exception) when (exception is JsonException || (!forChange && exception is IOException or UnauthorizedAccessException))
		{
			// The times only order the start page; without them every project is simply not opened yet.
			s_logger.Warn(exception, "The times of the last opening {0} cannot be read.", _timesFile);
		}

		return times;
	}

	private static void KeepCorruptFile(string file)
	{
		try
		{
			File.Copy(file, file + ".corrupt", overwrite: true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The unreadable list {0} could not be kept.", file);
		}
	}

	private async Task WriteListAsync(List<string> paths, CancellationToken cancellationToken)
	{
		using var memory = new MemoryStream();

		using (var writer = XmlWriter.Create(memory, new XmlWriterSettings { Indent = true, IndentChars = "\t", Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false) }))
			s_serializer.Serialize(writer, paths);

		await WriteFileAsync(_listFile, memory.ToArray(), cancellationToken).ConfigureAwait(false);
	}

	// Only the times of the projects on the list are kept.
	private async Task WriteTimesAsync(Dictionary<string, DateTime> times, List<string> paths, CancellationToken cancellationToken)
	{
		var stored = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		foreach (string path in paths.Where(times.ContainsKey))
			stored[path] = times[path].ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

		byte[] content = JsonSerializer.SerializeToUtf8Bytes(stored, new JsonSerializerOptions { WriteIndented = true });

		await WriteFileAsync(_timesFile, content, cancellationToken).ConfigureAwait(false);
	}

	private async Task WriteFileAsync(string path, byte[] content, CancellationToken cancellationToken)
	{
		_ = Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");

		AtomicWriteResult result = await _writer.WriteAsync(path, content, AtomicWriteOptions.Default, cancellationToken).ConfigureAwait(false);

		result.ThrowIfNotWritten(path, cancellationToken);
	}
}
