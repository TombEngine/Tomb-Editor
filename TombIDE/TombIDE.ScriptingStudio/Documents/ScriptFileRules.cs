using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombLib.Scripting;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Says which files of the script folder a feature may read, change, make, rename or delete, and reads their text as the studio has it. Each answer is a reason and no
/// text: the feature that asks says it in its own words.
/// </summary>
/// <remarks>
/// <para>
/// Every path is resolved below the script folder as the workspace spells it, so a path outside it, or one that leads out of it through a link, is refused before anything changes. An entry whose name
/// starts with a dot, or anything below one, belongs to the studio or the tools rather than to the script: the state folder (<c>.tide</c>), the language settings (<c>.luarc.json</c>, which say which
/// folders are the read-only library) and the API stubs (<c>.API</c>).
/// </para>
/// <para>
/// The checks belong to the UI thread, as the session does.
/// </para>
/// </remarks>
internal sealed class ScriptFileRules(DocumentSession documents, DocumentAccess access, ScriptWorkspace workspace, ExplorerFileOperations explorer)
{
	/// <summary>The most characters (UTF-16 units) that a file may have to be read or written this way; about 2 MB.</summary>
	public const int MaxCharacters = 2_000_000;

	private string ScriptFolder => Path.GetFullPath(workspace.ScriptFolder);

	/// <summary>
	/// Resolves a path to a file below the script folder.
	/// </summary>
	/// <param name="path">A path relative to the script folder, or a full path.</param>
	/// <returns>The full path of the file as the workspace spells it, or why there is none.</returns>
	public ScriptFilePath Resolve(string? path)
	{
		if (string.IsNullOrWhiteSpace(path))
			return new ScriptFilePath(null, ScriptFilePathProblem.Empty);

		string full;

		try
		{
			full = Path.IsPathFullyQualified(path) ? Path.GetFullPath(path) : Path.GetFullPath(path, ScriptFolder);
		}
		catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
		{
			return new ScriptFilePath(null, ScriptFilePathProblem.Invalid, exception);
		}

		if (!ScriptFolderPaths.TryResolve(workspace.ScriptFolder, full, out string? openPath))
			return new ScriptFilePath(null, ScriptFilePathProblem.Outside);

		return string.Equals(Path.TrimEndingDirectorySeparator(openPath), Path.TrimEndingDirectorySeparator(ScriptFolder), StringComparison.OrdinalIgnoreCase)
			? new ScriptFilePath(null, ScriptFilePathProblem.ScriptFolder)
			: new ScriptFilePath(openPath, ScriptFilePathProblem.None);
	}

	/// <summary>
	/// Writes a path relative to the script folder.
	/// </summary>
	/// <param name="fullPath">The full path.</param>
	/// <returns>The relative path.</returns>
	public string Relative(string fullPath)
		=> Path.GetRelativePath(ScriptFolder, fullPath);

	/// <summary>
	/// Tells whether a file is, or is in, an entry whose name starts with a dot.
	/// </summary>
	/// <param name="filePath">The full path of the file.</param>
	/// <returns><see langword="true"/> when the file belongs to the studio or a tool and not to the script.</returns>
	public bool IsHidden(string filePath)
		=> Relative(filePath).Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries).Any(static segment => segment.StartsWith('.'));

	/// <summary>
	/// Resolves a path to a script: a file below the script folder that is not hidden and that the studio has a language for.
	/// </summary>
	/// <param name="path">A path relative to the script folder, or a full path.</param>
	/// <returns>The full path of the file as the workspace spells it, or <see langword="null"/> when the path names no script. The file can be missing.</returns>
	public string? FindScript(string? path)
		=> Resolve(path).FullPath is { } filePath && !IsHidden(filePath) && documents.BindingOfPath(filePath) is not null ? filePath : null;

	/// <summary>
	/// Tells what keeps the text of a file from being changed.
	/// </summary>
	/// <param name="filePath">The full path of the file, from <see cref="Resolve"/>.</param>
	/// <returns>The first reason, or <see cref="ScriptFileProblem.None"/>.</returns>
	public ScriptFileProblem CheckChange(string filePath)
	{
		if (IsHidden(filePath))
			return ScriptFileProblem.Hidden;

		if (!File.Exists(filePath))
			return ScriptFileProblem.Missing;

		return documents.IsReadOnlyPath(filePath) ? ScriptFileProblem.Library : ScriptFileProblem.None;
	}

	/// <summary>
	/// Tells what keeps a new file from being made.
	/// </summary>
	/// <param name="filePath">The full path of the new file, from <see cref="Resolve"/>.</param>
	/// <returns>The first reason, or <see cref="ScriptFileProblem.None"/>.</returns>
	public ScriptFileProblem CheckCreate(string filePath)
	{
		if (IsHidden(filePath))
			return ScriptFileProblem.Hidden;

		if (File.Exists(filePath) || Directory.Exists(filePath))
			return ScriptFileProblem.Taken;

		return documents.IsReadOnlyPath(filePath) ? ScriptFileProblem.Library : ScriptFileProblem.None;
	}

	/// <summary>
	/// Tells what keeps a file from being renamed or moved.
	/// </summary>
	/// <param name="filePath">The full path of the file, from <see cref="Resolve"/>.</param>
	/// <param name="newFilePath">The full new path, from <see cref="Resolve"/>.</param>
	/// <returns>The first reason, or <see cref="ScriptFileProblem.None"/>. <see cref="ScriptFileProblem.Taken"/> is said of the new path, <see cref="ScriptFileProblem.Hidden"/> and <see cref="ScriptFileProblem.Library"/> of either.</returns>
	public ScriptFileProblem CheckRename(string filePath, string newFilePath)
	{
		if (IsHidden(filePath) || IsHidden(newFilePath))
			return ScriptFileProblem.Hidden;

		if (!File.Exists(filePath))
			return ScriptFileProblem.Missing;

		if (File.Exists(newFilePath) || Directory.Exists(newFilePath))
			return ScriptFileProblem.Taken;

		if (workspace.Profile.RequiredFiles.Any(required => string.Equals(Path.GetFullPath(Path.Combine(ScriptFolder, required)), filePath, StringComparison.OrdinalIgnoreCase)))
			return ScriptFileProblem.RequiredByEngine;

		if (documents.IsReadOnlyPath(filePath) || documents.IsReadOnlyPath(newFilePath))
			return ScriptFileProblem.Library;

		return documents.IsModified(DocumentUri.FromLocalPath(filePath)) ? ScriptFileProblem.Unsaved : ScriptFileProblem.None;
	}

	/// <summary>
	/// Tells what keeps a file from being sent to the recycle bin.
	/// </summary>
	/// <param name="filePath">The full path of the file, from <see cref="Resolve"/>.</param>
	/// <returns>The first reason, or <see cref="ScriptFileProblem.None"/>.</returns>
	public ScriptFileProblem CheckRecycle(string filePath)
	{
		if (IsHidden(filePath))
			return ScriptFileProblem.Hidden;

		if (!File.Exists(filePath))
			return ScriptFileProblem.Missing;

		if (explorer.FindRequiredFiles([filePath]).Count > 0)
			return ScriptFileProblem.RequiredByEngine;

		if (documents.IsReadOnlyPath(filePath))
			return ScriptFileProblem.Library;

		if (documents.IsModified(DocumentUri.FromLocalPath(filePath)))
			return ScriptFileProblem.Unsaved;

		return explorer.CanRecycle(filePath) ? ScriptFileProblem.None : ScriptFileProblem.NoRecycleBin;
	}

	/// <summary>
	/// Tells what keeps a file from being written at the moment, such as another program that has it in use.
	/// </summary>
	/// <param name="filePath">The full path of a file that exists.</param>
	/// <returns>What the disk said, or <see langword="null"/> when it can be written.</returns>
	public static string? FindWriteFailure(string filePath)
	{
		try
		{
			using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);

			return null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return exception.Message;
		}
	}

	/// <summary>
	/// Reads the text and the version of an open document after its editors handed their typing over; read together, so the version names exactly that text.
	/// </summary>
	/// <param name="uri">The document.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The text with its version, or <see langword="null"/> when it could not be read.</returns>
	public async Task<DocumentSnapshot?> ReadOpenAsync(DocumentUri uri, CancellationToken cancellationToken)
	{
		DocumentViewCoordinatorPublicationResult published = await documents.PublishPendingEditsAsync(uri, cancellationToken).ConfigureAwait(true);

		return published.Snapshot;
	}

	/// <summary>
	/// Reads the whole text of a file as the studio has it, without opening a tab or changing an editor: the text of its open document, the unsaved typing of the user included, or else the file on the disk.
	/// </summary>
	/// <param name="filePath">The full path of the file, from <see cref="Resolve"/>.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The text and where it came from, or why it was not read.</returns>
	public async Task<ScriptFileReading> ReadAsync(string filePath, CancellationToken cancellationToken)
	{
		if (IsHidden(filePath))
			return new ScriptFileReading(null, ScriptFileReadProblem.Hidden);

		DocumentUri uri = DocumentUri.FromLocalPath(filePath);
		bool isOpen = documents.Layout.FindTab(uri) is not null;
		bool isModified = isOpen && documents.IsModified(uri);

		if (isOpen)
		{
			if (await ReadOpenAsync(uri, cancellationToken).ConfigureAwait(true) is { } snapshot)
				return new ScriptFileReading(new ScriptFileText(snapshot.Content, IsOpen: true, documents.IsModified(uri), snapshot.Version), ScriptFileReadProblem.None);

			if (isModified)
				return new ScriptFileReading(null, ScriptFileReadProblem.UnsavedTextUnreadable);
		}

		if (!File.Exists(filePath))
			return new ScriptFileReading(null, ScriptFileReadProblem.Missing);

		try
		{
			// A character takes at most three bytes in UTF-8 (a pair of surrogates, two characters, takes four) and one in a code page, so a longer file has too many characters without
			// reading it.
			if (new FileInfo(filePath).Length / 3 > MaxCharacters)
				return new ScriptFileReading(null, ScriptFileReadProblem.TooLong);

			// The file is decoded as the studio opens it (UTF-8, else Windows-1252 or 1250), so the text, and what is copied from it, match the document that a write opens.
			if (await access.GetSnapshotAsync(filePath, cancellationToken).ConfigureAwait(true) is not { } snapshot)
				return new ScriptFileReading(null, ScriptFileReadProblem.NotDecoded);

			string text = snapshot.GetText(0, snapshot.TextLength);

			return text.Length > MaxCharacters
				? new ScriptFileReading(null, ScriptFileReadProblem.TooLong)
				: new ScriptFileReading(new ScriptFileText(text, isOpen, IsModified: false, Version: null), ScriptFileReadProblem.None);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return new ScriptFileReading(null, ScriptFileReadProblem.Unreadable, exception);
		}
	}
}

/// <summary>What <see cref="ScriptFileRules.Resolve"/> found.</summary>
/// <param name="FullPath">The full path as the workspace spells it, or <see langword="null"/> when there is a problem.</param>
/// <param name="Problem">Why the path names no file of the script.</param>
/// <param name="Failure">What the path could not be read for, for <see cref="ScriptFilePathProblem.Invalid"/>.</param>
internal sealed record ScriptFilePath(string? FullPath, ScriptFilePathProblem Problem, Exception? Failure = null);

/// <summary>Why a path names no file below the script folder.</summary>
internal enum ScriptFilePathProblem
{
	/// <summary>The path is below the script folder.</summary>
	None,

	/// <summary>No path was given.</summary>
	Empty,

	/// <summary>The text is no path.</summary>
	Invalid,

	/// <summary>The path is outside the script folder, or leads out of it through a link.</summary>
	Outside,

	/// <summary>The path is the script folder itself.</summary>
	ScriptFolder
}

/// <summary>What keeps a file of the script folder from being changed.</summary>
internal enum ScriptFileProblem
{
	/// <summary>Nothing.</summary>
	None,

	/// <summary>The file is, or is in, an entry whose name starts with a dot.</summary>
	Hidden,

	/// <summary>There is no such file.</summary>
	Missing,

	/// <summary>A file or folder has the new name already.</summary>
	Taken,

	/// <summary>The file is in a library folder of the language, which is read-only.</summary>
	Library,

	/// <summary>The engine needs the file.</summary>
	RequiredByEngine,

	/// <summary>The file has unsaved text in an editor.</summary>
	Unsaved,

	/// <summary>The drive of the file has no recycle bin.</summary>
	NoRecycleBin
}

/// <summary>What <see cref="ScriptFileRules.ReadAsync"/> read.</summary>
/// <param name="File">The text, or <see langword="null"/> when there is a problem.</param>
/// <param name="Problem">Why the file was not read.</param>
/// <param name="Failure">What the disk said, for <see cref="ScriptFileReadProblem.Unreadable"/>.</param>
internal sealed record ScriptFileReading(ScriptFileText? File, ScriptFileReadProblem Problem, Exception? Failure = null);

/// <summary>The text of a file of the script.</summary>
/// <param name="Text">The whole text.</param>
/// <param name="IsOpen">Whether a tab of the studio shows the file.</param>
/// <param name="IsModified">Whether the text is the unsaved text of the open document, which the file on the disk does not hold.</param>
/// <param name="Version">The version of the text in the editor, or <see langword="null"/> when the text was read from the disk.</param>
internal sealed record ScriptFileText(string Text, bool IsOpen, bool IsModified, long? Version);

/// <summary>Why the text of a file of the script was not read.</summary>
internal enum ScriptFileReadProblem
{
	/// <summary>It was read.</summary>
	None,

	/// <summary>The file is, or is in, an entry whose name starts with a dot.</summary>
	Hidden,

	/// <summary>There is no such file.</summary>
	Missing,

	/// <summary>The file has more than <see cref="ScriptFileRules.MaxCharacters"/> characters.</summary>
	TooLong,

	/// <summary>The file went away, or no encoding of the studio decodes it.</summary>
	NotDecoded,

	/// <summary>The unsaved text of the open document could not be read.</summary>
	UnsavedTextUnreadable,

	/// <summary>The disk did not give the file.</summary>
	Unreadable
}
