using Nickelony.Toolkit.FileOperations;
using System;
using System.Collections.Generic;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Extraction;

/// <summary>
/// The extraction of zip entries into a folder: <see cref="ArchiveExtractor"/> of the Toolkit, which resolves every entry through <see cref="ConfinedPath"/> before it writes anything and
/// publishes each file whole. This class is the <see cref="IArchiveExtractor"/> that the IDE injects, so that its services are tested with an extractor that fails.
/// </summary>
public sealed class ToolkitArchiveExtractor : IArchiveExtractor
{
	private readonly ArchiveExtractor _extractor = new();

	/// <inheritdoc/>
	public Task<ArchiveExtractionResult> ExtractAsync(
		IEnumerable<ZipArchiveEntry> entries,
		string targetDirectory,
		ArchiveExtractionOptions? options = null,
		IProgress<ArchiveExtractionProgress>? progress = null,
		CancellationToken cancellationToken = default)
		=> _extractor.ExtractAsync(entries, targetDirectory, options, progress, cancellationToken);

	/// <inheritdoc/>
	public Task<ArchiveExtractionResult> ExtractArchivesAsync(
		IReadOnlyList<string> archivePaths,
		string targetDirectory,
		ArchiveExtractionOptions? options = null,
		IProgress<ArchiveExtractionProgress>? progress = null,
		CancellationToken cancellationToken = default)
		=> _extractor.ExtractArchivesAsync(archivePaths, targetDirectory, options, progress, cancellationToken);
}
