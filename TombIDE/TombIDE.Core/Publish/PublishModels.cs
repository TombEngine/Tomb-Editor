using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TombIDE.Core.Projects;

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

	/// <summary>The folder of the archive that the files of the engine go to, with its slash.</summary>
	internal const string EnginePrefix = "Engine/";

	/// <summary>Whether the archive has a file of the engine: a launcher and an empty saves folder are not a game, and such an archive is not written.</summary>
	public bool HasEngineFiles => Entries.Any(static entry => entry.SourcePath is not null && entry.ArchivePath.StartsWith(EnginePrefix, StringComparison.Ordinal));

	/// <summary>
	/// Lists the compiled levels of the archive.
	/// </summary>
	/// <param name="project">The project, whose engine names the extension of a compiled level.</param>
	/// <returns>The files with that extension, in the order of the archive.</returns>
	public IEnumerable<PublishEntry> CompiledLevels(Project project)
		=> Entries.Where(entry => entry.ArchivePath.EndsWith(project.Engine.DataFileExtension, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// What to publish and where to write it.
/// </summary>
/// <param name="OutputPath">The zip file to write. A file that is there is not touched before the archive is done, and replaced then only with <see cref="Replaces"/>.</param>
/// <param name="ReadmeText">The text of the <c>README.txt</c> at the archive root, or <see langword="null"/> (or white space) for an archive without one.</param>
public sealed record PublishRequest(string OutputPath, string? ReadmeText = null)
{
	/// <summary>Gets a value indicating whether a file at <see cref="OutputPath"/> may be replaced, because the user agreed. Otherwise the publish fails, also when the file comes while the archive is written.</summary>
	public bool Replaces { get; init; }

	/// <summary>
	/// Gets the size that the README adds to the archive, before it is compressed.
	/// </summary>
	/// <param name="readmeText">The text, or <see langword="null"/>.</param>
	/// <returns>The size in bytes; 0 for a text of white space alone, which gives an archive without a README.</returns>
	public static long ReadmeSize(string? readmeText)
		=> string.IsNullOrWhiteSpace(readmeText) ? 0 : Encoding.UTF8.GetByteCount(readmeText);
}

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
