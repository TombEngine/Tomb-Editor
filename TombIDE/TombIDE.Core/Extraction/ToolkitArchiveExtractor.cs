using Nickelony.Toolkit.ArchiveExtraction;
using Nickelony.Toolkit.AtomicFiles;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Extraction;

/// <summary>
/// The extraction of zip entries into a folder: <see cref="ArchiveExtractor"/> of the Toolkit, which resolves every entry through <see cref="ConfinedPathResolver"/> before it writes anything and
/// publishes each file whole. This class is the <see cref="IArchiveExtractor"/> that the IDE injects, so that its services are tested with an extractor that fails.
/// </summary>
/// <remarks>
/// <para>
/// An entry name that is not a path at all (only blanks, a device name that the system refuses) makes <see cref="ConfinedPathResolver"/> throw <see cref="InvalidDataException"/>, which names
/// the entry, while the extraction is planned, before anything is written; the contract of <see cref="IArchiveExtractor"/> calls every refused entry an <see cref="InvalidDataException"/>,
/// which the callers report as an archive that cannot be extracted safely.
/// </para>
/// <para>
/// A file that replaces one that another program holds (a security program that scans an executable the extraction just wrote) waits for it as
/// <see cref="HeldFileReplaceRetry.Default"/> says.
/// </para>
/// </remarks>
public sealed class ToolkitArchiveExtractor : IArchiveExtractor
{
	private readonly ArchiveExtractor _extractor = new(new AtomicFileWriter(HeldFileReplaceRetry.Default.Wrap(AtomicFilePrimitives.Default)));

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
