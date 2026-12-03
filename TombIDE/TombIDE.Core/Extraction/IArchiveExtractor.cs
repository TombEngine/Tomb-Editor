using Nickelony.Toolkit.ArchiveExtraction;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Extraction;

/// <summary>
/// Unpacks archives into a folder. Nothing is ever written outside of that folder. The one implementation is <see cref="ToolkitArchiveExtractor"/>; the interface is the seam that lets a test make an
/// extraction fail.
/// </summary>
public interface IArchiveExtractor
{
	/// <summary>
	/// Extracts entries into a folder. Every target path is resolved before the first byte is written, so an archive with one escaping entry extracts nothing at all.
	/// </summary>
	/// <param name="entries">The entries. Entries of several archives can be given together, so that one bad entry stops the whole install.</param>
	/// <param name="targetDirectory">The folder that receives the entries. It is created when it is needed.</param>
	/// <param name="options">How the entries are written, or <see langword="null"/> for <see cref="ArchiveExtractionOptions.Default"/>.</param>
	/// <param name="progress">Receives the progress after every entry.</param>
	/// <param name="cancellationToken">A token that stops the extraction between two entries, or inside a large one. The file that was being written is deleted; the files that were done stay.</param>
	/// <returns>What was written.</returns>
	/// <exception cref="InvalidDataException">An entry would be written outside of the target folder (see <see cref="ConfinedPathResolver"/>).</exception>
	/// <exception cref="OperationCanceledException">The token was canceled.</exception>
	Task<ArchiveExtractionResult> ExtractAsync(
		IEnumerable<ZipArchiveEntry> entries,
		string targetDirectory,
		ArchiveExtractionOptions? options = null,
		IProgress<ArchiveExtractionProgress>? progress = null,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// Extracts the zip files into a folder, one after the other in the order given, as one extraction: a later archive replaces the files of an earlier one, and the paths of
	/// all of them are checked before anything is written.
	/// </summary>
	/// <param name="archivePaths">The zip files.</param>
	/// <param name="targetDirectory">The folder that receives the entries.</param>
	/// <param name="options">How the entries are written, or <see langword="null"/> for <see cref="ArchiveExtractionOptions.Default"/>.</param>
	/// <param name="progress">Receives the progress after every entry.</param>
	/// <param name="cancellationToken">A token that stops the extraction.</param>
	/// <returns>What was written.</returns>
	/// <exception cref="InvalidDataException">An archive is not a zip file, or an entry would be written outside of the target folder.</exception>
	Task<ArchiveExtractionResult> ExtractArchivesAsync(
		IReadOnlyList<string> archivePaths,
		string targetDirectory,
		ArchiveExtractionOptions? options = null,
		IProgress<ArchiveExtractionProgress>? progress = null,
		CancellationToken cancellationToken = default);
}
