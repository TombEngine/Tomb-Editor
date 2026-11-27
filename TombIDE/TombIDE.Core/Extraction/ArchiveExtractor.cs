using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Extraction;

/// <summary>
/// The extraction of zip entries into a folder, confined to that folder (see <see cref="ConfinedPath"/>), asynchronous, with progress and cancellation.
/// </summary>
public sealed class ArchiveExtractor : IArchiveExtractor
{
	private const int BufferSize = 81920;

	/// <inheritdoc/>
	public async Task<ExtractionResult> ExtractAsync(
		IEnumerable<ZipArchiveEntry> entries,
		string targetDirectory,
		ExtractionOptions? options = null,
		IProgress<ExtractionProgress>? progress = null,
		CancellationToken cancellationToken = default)
	{
		options ??= ExtractionOptions.Default;

		// Every target path is resolved first, so that an archive with an escaping entry extracts nothing at all: not even the target folder is created for it.
		List<PlannedEntry> plan = Plan(entries, targetDirectory, options);

		cancellationToken.ThrowIfCancellationRequested();

		_ = Directory.CreateDirectory(targetDirectory);

		int written = 0;
		int skipped = 0;
		int folders = 0;
		int processed = 0;

		foreach (PlannedEntry planned in plan)
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (planned.TargetPath is not null)
			{
				if (planned.IsDirectory)
				{
					_ = Directory.CreateDirectory(planned.TargetPath);
					folders++;
				}
				else if (await ExtractFileAsync(planned.Entry, planned.TargetPath, options.Overwrite, cancellationToken).ConfigureAwait(false))
				{
					written++;
				}
				else
				{
					skipped++;
				}
			}

			processed++;
			progress?.Report(new ExtractionProgress(processed, plan.Count, planned.Entry.FullName));
		}

		return new ExtractionResult(written, skipped, folders);
	}

	/// <inheritdoc/>
	public async Task<ExtractionResult> ExtractArchivesAsync(
		IReadOnlyList<string> archivePaths,
		string targetDirectory,
		ExtractionOptions? options = null,
		IProgress<ExtractionProgress>? progress = null,
		CancellationToken cancellationToken = default)
	{
		var archives = new List<ZipArchive>();

		try
		{
			foreach (string path in archivePaths)
				archives.Add(OpenArchive(path));

			return await ExtractAsync(archives.SelectMany(static archive => archive.Entries), targetDirectory, options, progress, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			foreach (ZipArchive archive in archives)
				archive.Dispose();
		}
	}

	private static ZipArchive OpenArchive(string path)
	{
		FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);

		try
		{
			return new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
		}
		catch (InvalidDataException exception)
		{
			stream.Dispose();

			throw new InvalidDataException("The archive " + Path.GetFileName(path) + " is not a valid zip file: " + exception.Message, exception);
		}
	}

	private static List<PlannedEntry> Plan(IEnumerable<ZipArchiveEntry> entries, string targetDirectory, ExtractionOptions options)
	{
		var plan = new List<PlannedEntry>();

		foreach (ZipArchiveEntry entry in entries)
		{
			string relativePath = TrimSubPath(entry.FullName, options.SubPathToTrim);
			bool isExtracted = !string.IsNullOrEmpty(relativePath) && (options.ShouldExtract?.Invoke(relativePath) ?? true);
			string? targetPath = isExtracted ? PlanTarget(entry, targetDirectory, relativePath) : null;

			plan.Add(new PlannedEntry(entry, targetPath, IsDirectory(entry)));
		}

		return plan;
	}

	// A directory entry can be the target folder itself ("./"); a file entry cannot (it would replace the folder), and it is rejected before anything is written.
	private static string PlanTarget(ZipArchiveEntry entry, string targetDirectory, string relativePath)
	{
		string fullPath = ConfinedPath.Resolve(targetDirectory, relativePath);
		string target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(targetDirectory));

		if (!IsDirectory(entry) && Path.TrimEndingDirectorySeparator(fullPath).Equals(target, StringComparison.OrdinalIgnoreCase))
			throw new InvalidDataException("The archive entry \"" + relativePath + "\" is a file that would replace the target folder \"" + target + "\".");

		return fullPath;
	}

	private static bool IsDirectory(ZipArchiveEntry entry)
		=> entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\');

	private static string TrimSubPath(string fullPath, string? subPathToTrim)
	{
		if (string.IsNullOrEmpty(subPathToTrim))
			return fullPath;

		if (fullPath.StartsWith(subPathToTrim, StringComparison.OrdinalIgnoreCase))
			return fullPath[subPathToTrim.Length..];

		// The entry is outside of the prefix: only its file name is kept.
		return Path.GetFileName(fullPath);
	}

	// Returns false when the file was left alone. A file that was cut short by a cancellation or an error is deleted, so that no half-written file stays behind.
	private static async Task<bool> ExtractFileAsync(ZipArchiveEntry entry, string targetPath, bool overwrite, CancellationToken cancellationToken)
	{
		if (!overwrite && File.Exists(targetPath))
			return false;

		string? folder = Path.GetDirectoryName(targetPath);

		if (!string.IsNullOrEmpty(folder))
			_ = Directory.CreateDirectory(folder);

		bool isComplete = false;

		try
		{
			using (Stream source = entry.Open())
			using (var destination = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, useAsync: true))
				await source.CopyToAsync(destination, BufferSize, cancellationToken).ConfigureAwait(false);

			isComplete = true;
		}
		finally
		{
			if (!isComplete)
				TryDelete(targetPath);
		}

		File.SetLastWriteTimeUtc(targetPath, entry.LastWriteTime.UtcDateTime);

		return true;
	}

	private static void TryDelete(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The file stays; the error that is being handled is the one that counts.
		}
	}

	private sealed record PlannedEntry(ZipArchiveEntry Entry, string? TargetPath, bool IsDirectory);
}
