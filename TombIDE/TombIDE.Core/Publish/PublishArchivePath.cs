using System;
using System.IO;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Publish;

/// <summary>
/// The rules for the path of a release archive, the same for the Publish page and for the command of an agent: where the archive is written by default, and what a path must be.
/// </summary>
public static class PublishArchivePath
{
	/// <summary>
	/// Suggests the path of the archive: the suggested file name in the project folder.
	/// </summary>
	/// <param name="publisher">The service that suggests the name.</param>
	/// <param name="project">The project.</param>
	/// <returns>The full path.</returns>
	public static string Suggest(IPublishService publisher, Project project)
		=> Path.Combine(project.Root, publisher.SuggestFileName(project));

	/// <summary>
	/// Checks the path of an archive.
	/// </summary>
	/// <param name="path">The path, as it was typed.</param>
	/// <returns>What is wrong with it.</returns>
	public static PublishPathCheck Check(string path)
	{
		string trimmed = path.Trim();

		if (trimmed.Length == 0)
			return new PublishPathCheck(PublishPathProblem.Empty);

		try
		{
			string full = Path.GetFullPath(trimmed);
			string folder = Path.GetDirectoryName(full) ?? string.Empty;
			string fileName = Path.GetFileName(full);

			if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
				return new PublishPathCheck(PublishPathProblem.Invalid);

			if (fileName.Length == 0 || !string.Equals(Path.GetExtension(full), ".zip", StringComparison.OrdinalIgnoreCase))
				return new PublishPathCheck(PublishPathProblem.NotZip);

			return Directory.Exists(folder) ? new PublishPathCheck(PublishPathProblem.None) : new PublishPathCheck(PublishPathProblem.FolderMissing, folder);
		}
		catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
		{
			return new PublishPathCheck(PublishPathProblem.Invalid);
		}
	}
}

/// <summary>
/// What is wrong with the path of a release archive.
/// </summary>
public enum PublishPathProblem
{
	/// <summary>Nothing: an archive can be written there.</summary>
	None,

	/// <summary>The path is empty.</summary>
	Empty,

	/// <summary>The path has characters that a path cannot have, or is too long.</summary>
	Invalid,

	/// <summary>The path does not name a <c>.zip</c> file.</summary>
	NotZip,

	/// <summary>The folder of the archive is not there.</summary>
	FolderMissing
}

/// <summary>
/// The result of the check of the path of a release archive.
/// </summary>
/// <param name="Problem">What is wrong.</param>
/// <param name="Folder">The folder that is missing (<see cref="PublishPathProblem.FolderMissing"/>), or <see langword="null"/>.</param>
public sealed record PublishPathCheck(PublishPathProblem Problem, string? Folder = null)
{
	/// <summary>Whether an archive can be written there.</summary>
	public bool IsValid => Problem == PublishPathProblem.None;
}
