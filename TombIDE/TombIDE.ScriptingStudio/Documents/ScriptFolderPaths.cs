using Nickelony.Toolkit.LocalPaths;
using System.Diagnostics.CodeAnalysis;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// How a file below the script folder is told to the studio: by one spelling, the one that the workspace writes the folder in, whatever spelling the caller used.
/// </summary>
/// <remarks>
/// <para>
/// The script folder can sit on a junction, a mapped or <c>subst</c> drive or a short name, so one file has several spellings, and a tab, a buffer and an edit are found by the URI
/// they were made with. The rule is the final path of the file, then the part of it below the final path of the folder, written below the folder as the workspace spells it. That path
/// holds no link below the folder, so it is the one that a fence can trust, and it is the one that every opener of the studio gives to the session.
/// </para>
/// <para>
/// Known and left alone, as the library documents them: a local process that swaps a link between the test and the open, and a hard link, which is no link that can be seen.
/// </para>
/// <para>
/// The mapping works from the real path of a folder that sits on a <c>subst</c> or a mapped drive, because the final path of the folder is the real one. A spelling on another drive that
/// neither the folder nor its final path names (for example <c>subst S:</c> onto a workspace that is on C:) stays a second spelling: the library refuses to resolve a path that is spelled on
/// another volume than the folder, so such a path is opened as the user wrote it.
/// </para>
/// </remarks>
internal static class ScriptFolderPaths
{
	/// <summary>
	/// Resolves a path against the script folder.
	/// </summary>
	/// <param name="scriptFolder">The script folder, as the workspace spells it.</param>
	/// <param name="path">The path, which need not exist.</param>
	/// <param name="openPath">
	/// The path to open when the outcome is <see cref="ScriptPathOutcome.Inside"/>: the final file below the folder as the workspace spells it; otherwise <see langword="null"/>.
	/// </param>
	/// <returns>Where the path leads.</returns>
	public static ScriptPathOutcome Resolve(string scriptFolder, string path, out string? openPath)
		=> new ScriptFolderResolver(scriptFolder).Resolve(path, out openPath);

	/// <summary>
	/// Resolves a path against the script folder, as <see cref="Resolve"/> does.
	/// </summary>
	/// <param name="scriptFolder">The script folder, as the workspace spells it.</param>
	/// <param name="path">The path, which need not exist.</param>
	/// <param name="openPath">The path to open when the method returns <see langword="true"/>; otherwise <see langword="null"/>.</param>
	/// <returns><see langword="true"/> when the path leads to the folder or below it.</returns>
	public static bool TryResolve(string scriptFolder, string path, [NotNullWhen(true)] out string? openPath)
		=> Resolve(scriptFolder, path, out openPath) == ScriptPathOutcome.Inside;

	/// <summary>
	/// Gives the document as the workspace knows it, so a tab, a buffer, a version and a diagnostic are found whatever spelling the caller used (a junction, a mapped drive or a short name).
	/// </summary>
	/// <param name="scriptFolder">The script folder, as the workspace spells it.</param>
	/// <param name="uri">The document, in any spelling.</param>
	/// <param name="document">The URI of the file that the path finally leads to, written below the folder; <see langword="null"/> when the method returns <see langword="false"/>.</param>
	/// <param name="openPath">The path to open; <see langword="null"/> when the method returns <see langword="false"/>.</param>
	/// <returns><see langword="true"/> when the document is in the script folder.</returns>
	public static bool TryGetDocument(string scriptFolder, DocumentUri uri, [NotNullWhen(true)] out DocumentUri? document, [NotNullWhen(true)] out string? openPath)
	{
		document = null;
		openPath = null;

		if (uri.LocalPath is not { } path || !TryResolve(scriptFolder, path, out openPath))
			return false;

		document = DocumentUri.FromLocalPath(openPath);

		return true;
	}

	/// <summary>
	/// Gives the spelling that the session knows a path by: the workspace spelling for a file below the script folder, and the full path as it is for any other.
	/// </summary>
	/// <param name="scriptFolder">The script folder, as the workspace spells it.</param>
	/// <param name="path">The path, which need not exist (the destination of a save or a rename is not there yet).</param>
	/// <returns>The path to key a tab by. A path that leads outside the folder, or cannot be resolved, is the user's own and keeps its spelling.</returns>
	public static string InWorkspaceSpelling(string scriptFolder, string path)
		=> new ScriptFolderResolver(scriptFolder).InWorkspaceSpelling(path);
}

/// <summary>
/// Where a path leads, seen from the script folder.
/// </summary>
internal enum ScriptPathOutcome
{
	/// <summary>The path leads to the script folder or below it.</summary>
	Inside,

	/// <summary>The text is not a path that can be read.</summary>
	NotAPath,

	/// <summary>The path is outside the folder, leads out of it through a link, or a link on the way cannot be followed.</summary>
	Outside
}
