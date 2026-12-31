using Nickelony.Toolkit.FileOperations;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Extraction;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.Game;

/// <summary>
/// What the check of a new name of the launcher found.
/// </summary>
public enum LauncherNameStatus
{
	/// <summary>The launcher can be renamed to the name.</summary>
	Ok,

	/// <summary>The project has no launcher (the legacy project structure).</summary>
	NoLauncher,

	/// <summary>The name has nothing in it once the characters that a file name cannot have are left out.</summary>
	Empty,

	/// <summary>The name is the one that the launcher has.</summary>
	Unchanged,

	/// <summary>Another file or folder of the project folder has the name.</summary>
	Taken,

	/// <summary>The name is the name of the executable of the engine, which the launcher starts.</summary>
	EngineExecutable,

	/// <summary>The name is not a name that Windows lets a file have (the name of a device, a trailing dot).</summary>
	Invalid,

	/// <summary>The name is fine, and the file system refused the rename (the launcher is running). It is the status of a failed rename; the check of a name never gives it.</summary>
	Failed
}

/// <summary>
/// The result of the check of a new name of the launcher.
/// </summary>
/// <param name="Status">Whether the launcher can have the name, and if it cannot, why.</param>
/// <param name="Name">The name that the launcher gets: what the user typed, without the characters that a file name cannot have and without the blanks at its ends.</param>
/// <param name="FileName">The file name of the launcher with that name (<c>Name.exe</c>).</param>
/// <param name="CurrentName">The name that the launcher has, without <c>.exe</c>; <see langword="null"/> when the project has no launcher.</param>
public sealed record LauncherNameCheck(LauncherNameStatus Status, string Name, string FileName, string? CurrentName)
{
	/// <summary>Whether the launcher can be renamed to the name.</summary>
	public bool IsOk => Status == LauncherNameStatus.Ok;
}

/// <summary>
/// A launcher that was renamed.
/// </summary>
/// <param name="OldPath">The full path that the launcher had.</param>
/// <param name="NewPath">The full path that the launcher has now.</param>
public sealed record LauncherRenameResult(string OldPath, string NewPath);

/// <summary>
/// The launcher was not renamed.
/// </summary>
public sealed class LauncherRenameException : Exception
{
	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="status">Why the name is refused; <see cref="LauncherNameStatus.Failed"/> when the name was fine and the file system refused (the launcher is running).</param>
	/// <param name="message">The message.</param>
	/// <param name="innerException">The error that ended the rename, if there was one.</param>
	public LauncherRenameException(LauncherNameStatus status, string message, Exception? innerException = null)
		: base(message, innerException)
		=> Status = status;

	/// <summary>Why the name is refused; <see cref="LauncherNameStatus.Failed"/> when the name was fine and the file system refused.</summary>
	public LauncherNameStatus Status { get; }
}

/// <summary>
/// Renames the launcher of a project (ported from the old Special Functions). The launcher stays recognizable under any name, because its original file name, which is
/// <c>launch.exe</c>, is in its version resource: Launch Game, the launcher update, the splash preview and Publish keep finding it.
/// </summary>
public interface ILauncherRenamer
{
	/// <summary>
	/// Checks a name that the user typed. Nothing is changed.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="typedName">The name as the user typed it, with or without <c>.exe</c> left out.</param>
	/// <returns>The check.</returns>
	LauncherNameCheck Check(Project project, string typedName);

	/// <summary>
	/// Renames the launcher.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now; the name is checked again when the rename has its turn, which follows a rename of the project.</param>
	/// <param name="typedName">The name as the user typed it.</param>
	/// <param name="cancellationToken">A token that cancels the rename before the file is moved.</param>
	/// <returns>Where the launcher was and where it is.</returns>
	/// <exception cref="LauncherRenameException">The name is refused, or the launcher cannot be moved (it is running).</exception>
	Task<LauncherRenameResult> RenameAsync(Func<Project> currentProject, string typedName, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="ILauncherRenamer"/>
public sealed class LauncherRenamer : ILauncherRenamer
{
	private const string Extension = ".exe";

	private readonly SemaphoreSlim _gate = new(1, 1);

	/// <inheritdoc/>
	public LauncherNameCheck Check(Project project, string typedName)
	{
		string? launcher = project.FindProjectLauncher();
		string name = Clean(typedName);
		string fileName = name + Extension;

		if (launcher is null)
			return new LauncherNameCheck(LauncherNameStatus.NoLauncher, name, fileName, null);

		string current = Path.GetFileNameWithoutExtension(launcher);

		if (name.Length == 0)
			return new LauncherNameCheck(LauncherNameStatus.Empty, name, fileName, current);

		if (string.Equals(name, current, StringComparison.Ordinal))
			return new LauncherNameCheck(LauncherNameStatus.Unchanged, name, fileName, current);

		if (FileNamePolicy.Windows.Validate(fileName) is { Severity: FileOperationSeverity.Error } || !string.Equals(ProjectFileNames.Sanitize(name), name, StringComparison.Ordinal))
			return new LauncherNameCheck(LauncherNameStatus.Invalid, name, fileName, current);

		if (project.Engine.Executables.Names.Any(executable => string.Equals(executable, fileName, StringComparison.OrdinalIgnoreCase)))
			return new LauncherNameCheck(LauncherNameStatus.EngineExecutable, name, fileName, current);

		// Another file or folder of that name is in the way; the launcher itself under another spelling of case is not (that is a rename that only changes case).
		string target = Path.Combine(Path.GetDirectoryName(launcher) ?? project.Root, fileName);
		bool taken = (File.Exists(target) || Directory.Exists(target)) && !string.Equals(Path.GetFileName(launcher), fileName, StringComparison.OrdinalIgnoreCase);

		return new LauncherNameCheck(taken ? LauncherNameStatus.Taken : LauncherNameStatus.Ok, name, fileName, current);
	}

	/// <inheritdoc/>
	public async Task<LauncherRenameResult> RenameAsync(Func<Project> currentProject, string typedName, CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			cancellationToken.ThrowIfCancellationRequested();

			// The project is asked for when the rename has its turn, which follows a rename of the project that came between.
			return await Task.Run(() => Rename(currentProject(), typedName), cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	// What a file name is made of: the characters that it cannot have are left out (they are not replaced), then the blanks and the dots at its ends, which Windows would drop.
	private static string Clean(string typedName)
	{
		string name = ProjectFileNames.RemoveInvalidCharacters(typedName).Trim();

		// The dialog shows the extension after the box; one that the user typed as well is the same extension, not a second one.
		if (name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
			name = name[..^Extension.Length];

		return name.TrimEnd('.', ' ');
	}

	private static LauncherRenameResult Rename(Project project, string typedName)
	{
		LauncherNameCheck check = new LauncherRenamer().Check(project, typedName);

		if (!check.IsOk || project.FindProjectLauncher() is not { } launcher)
			throw new LauncherRenameException(check.Status, "The launcher cannot be renamed to '" + check.Name + "': " + check.Status + ".");

		string target = Path.Combine(Path.GetDirectoryName(launcher) ?? project.Root, check.FileName);

		try
		{
			if (string.Equals(launcher, target, StringComparison.OrdinalIgnoreCase))
				MoveCaseOnly(launcher, target);
			else
				Move(launcher, target);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new LauncherRenameException(LauncherNameStatus.Failed, "The launcher " + launcher + " could not be renamed: it may be running.", exception);
		}

		return new LauncherRenameResult(launcher, target);
	}

	// Windows does not move a file while something reads it. The Game page reads the launcher for its icon after each change, and a security program scans it: both let go of it
	// soon, so the move is tried again for a moment before the rename is refused.
	private static void Move(string source, string destination)
		=> HeldFileReplaceRetry.Default.Run(() => File.Move(source, destination));

	// A name that differs in case only goes through a name in between, which the file system needs; when the second step fails, the file goes back to its old name.
	private static void MoveCaseOnly(string launcher, string target)
	{
		string temporary = target + ".renaming-" + Guid.NewGuid().ToString("N")[..6];

		Move(launcher, temporary);

		try
		{
			Move(temporary, target);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			Move(temporary, launcher);

			throw;
		}
	}
}
