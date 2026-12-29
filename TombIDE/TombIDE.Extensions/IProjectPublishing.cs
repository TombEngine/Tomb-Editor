using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// Makes the release archive of the open projects as the Publish page of TombIDE does. An extension can check the size and the levels of a release, or make the archive and take it to the site where players get
/// it. It can be used on any thread.
/// Only TombIDE implements it, and a later version can add members.
/// </summary>
public interface IProjectPublishing
{
	/// <summary>
	/// Reads what the archive would have in it now. Nothing is written.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Cancels the reading.</param>
	/// <returns>The content, or <see langword="null"/> when the project is not open or its files cannot be listed.</returns>
	Task<ReleaseContent?> ReadContentAsync(ProjectId project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Makes the archive. The levels and the script go into it as they were built last, so build them first (<see cref="IProjectBuilds"/>). When the file exists, TombIDE asks the user, each time, whether it may be
	/// replaced. A file that comes while the archive is made is not replaced, and the work fails.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="release">Where the archive goes and what is added to it, or <see langword="null"/> for the usual file without a README.</param>
	/// <param name="progress">Gets how far the archive is, from 0 to 1, in the background. A <see cref="Progress{T}"/> that was made on the UI thread brings it there.</param>
	/// <param name="cancellationToken">Cancels the work. A file that is there then stays as it was, as after a failure.</param>
	/// <returns>The outcome. It is refused while the levels are being built, and for a project without a level.</returns>
	/// <exception cref="ArgumentException"><see cref="Release.FileName"/> is not a full path.</exception>
	Task<PublishOutcome> PublishAsync(ProjectId project, Release? release = null, IProgress<double>? progress = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// What a release archive has in it.
/// </summary>
public sealed record ReleaseContent
{
	/// <summary>Gets the files, in the order in which they are written, without a README.</summary>
	public required IReadOnlyList<ReleaseFile> Files { get; init; }

	/// <summary>Gets the full path of the archive that the Publish page offers.</summary>
	public required string SuggestedFileName { get; init; }

	/// <summary>Gets why the project cannot be published at the moment, in the language of the user, or <see langword="null"/> when it can.</summary>
	public string? Obstacle { get; init; }

	/// <summary>Gets the size of all files in bytes before they are compressed.</summary>
	public long Size => Files.Sum(static file => file.Size);
}

/// <summary>
/// A file in a release archive.
/// </summary>
/// <param name="Path">The path in the archive, with <c>/</c> between the folders.</param>
/// <param name="Size">The size in bytes before it is compressed.</param>
public sealed record ReleaseFile(string Path, long Size)
{
	/// <summary>Gets the full path of the file in the project, or <see langword="null"/> for one that TombIDE makes for the archive.</summary>
	public string? SourceFile { get; init; }

	/// <summary>Gets a value indicating whether it is a built level. A level that was never built is missing in the archive.</summary>
	public bool IsLevel { get; init; }
}

/// <summary>
/// A release archive to be made.
/// </summary>
public sealed record Release
{
	/// <summary>Gets the full path of the <c>.zip</c> file, or <see langword="null"/> for the one that the Publish page offers. Its folder must exist.</summary>
	public string? FileName { get; init; }

	/// <summary>Gets the text of the file <c>README.txt</c>, or <see langword="null"/> for an archive without one.</summary>
	public string? ReadmeText { get; init; }
}

/// <summary>
/// What became of a release archive.
/// </summary>
/// <param name="Kind">How it ended.</param>
public sealed record PublishOutcome(OutcomeKind Kind) : Outcome(Kind)
{
	/// <summary>Gets the full path of the archive that was made, or <see langword="null"/>.</summary>
	public string? FileName { get; init; }

	/// <summary>Gets the size of the archive in bytes.</summary>
	public long Size { get; init; }

	/// <summary>Gets the number of files in the archive.</summary>
	public int FileCount { get; init; }
}
