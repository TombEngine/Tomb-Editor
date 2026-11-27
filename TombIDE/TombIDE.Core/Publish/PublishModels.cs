using System;
using System.Collections.Generic;
using System.Linq;

namespace TombIDE.Core.Publish;

/// <summary>
/// One file of a release archive.
/// </summary>
/// <param name="ArchivePath">The path in the archive, with <c>/</c> as the separator (<c>Engine/data/level.bin</c>, <c>PLAY.exe</c>).</param>
/// <param name="SourcePath">The file that it is read from, or <see langword="null"/> for a file that the archive makes up (the empty <c>keep.me</c> of a saves folder, the README).</param>
/// <param name="Size">The size of the file in bytes.</param>
public sealed record PublishEntry(string ArchivePath, string? SourcePath, long Size);

/// <summary>
/// What a release archive of a project will contain.
/// </summary>
/// <param name="Entries">The files, in the order that they are written.</param>
public sealed record PublishPlan(IReadOnlyList<PublishEntry> Entries)
{
	/// <summary>The number of files.</summary>
	public int FileCount => Entries.Count;

	/// <summary>The size of all the files together, before they are compressed.</summary>
	public long TotalSize => Entries.Sum(static entry => entry.Size);

	/// <summary>Whether the archive has a file at its root that launches the game (the launcher of the project, or else the engine executable).</summary>
	public bool HasLauncher => Entries.Any(static entry => !entry.ArchivePath.Contains('/', StringComparison.Ordinal) && entry.SourcePath is not null);
}

/// <summary>
/// What to publish and where to write it.
/// </summary>
/// <param name="OutputPath">The zip file to write. A file that is there is replaced when the archive is done; until then it is not touched.</param>
/// <param name="ReadmeText">The text of the <c>README.txt</c> at the archive root, or <see langword="null"/> (or white space) for an archive without one.</param>
public sealed record PublishRequest(string OutputPath, string? ReadmeText = null);

/// <summary>
/// What a published archive is.
/// </summary>
/// <param name="ArchivePath">The zip file that was written.</param>
/// <param name="FileCount">The number of files in it.</param>
/// <param name="ArchiveSize">The size of the zip file in bytes.</param>
public sealed record PublishResult(string ArchivePath, int FileCount, long ArchiveSize);

/// <summary>
/// How far a publish is.
/// </summary>
/// <param name="CurrentFile">The archive path of the file that was added last, or <see langword="null"/> before the first one.</param>
/// <param name="Processed">The number of files that are done.</param>
/// <param name="Total">The number of files of the archive.</param>
public sealed record PublishProgress(string? CurrentFile, int Processed, int Total)
{
	/// <summary>How far the archive is, from 0 to 1.</summary>
	public double Fraction => Total == 0 ? 0.0 : (double)Processed / Total;
}
