using System;

namespace TombIDE.Core.Extraction;

/// <summary>
/// How the entries of an archive are written.
/// </summary>
public sealed record ExtractionOptions
{
	/// <summary>The defaults: files that are there are replaced, and every entry keeps its path.</summary>
	public static readonly ExtractionOptions Default = new();

	/// <summary>Whether a file that is there is replaced. When it is <see langword="false"/> the file stays and the entry counts as skipped.</summary>
	public bool Overwrite { get; init; } = true;

	/// <summary>
	/// A prefix of the entry paths that is removed (<c>Engine/Bin/</c> turns <c>Engine/Bin/x64/game.exe</c> into <c>x64/game.exe</c>), or <see langword="null"/>. An entry that does not
	/// have the prefix keeps only its file name.
	/// </summary>
	public string? SubPathToTrim { get; init; }

	/// <summary>
	/// Decides which entries are extracted, by the full name of the entry in the archive (after <see cref="SubPathToTrim"/> is applied), or <see langword="null"/> to extract all of them. An
	/// entry that is not extracted is not checked for its path either, and counts as processed.
	/// </summary>
	public Func<string, bool>? ShouldExtract { get; init; }
}

/// <summary>
/// How far an extraction is.
/// </summary>
/// <param name="Processed">The number of entries that are done, including the ones that were skipped.</param>
/// <param name="Total">The number of entries of the extraction.</param>
/// <param name="CurrentEntry">The name of the entry that was done last.</param>
public sealed record ExtractionProgress(int Processed, int Total, string CurrentEntry);

/// <summary>
/// What an extraction wrote.
/// </summary>
/// <param name="FilesWritten">The number of files that were written.</param>
/// <param name="FilesSkipped">The number of files that were left alone because they existed and <see cref="ExtractionOptions.Overwrite"/> was off.</param>
/// <param name="FoldersCreated">The number of folder entries that were created.</param>
public sealed record ExtractionResult(int FilesWritten, int FilesSkipped, int FoldersCreated);
