using NLog;
using System;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Launching;

/// <summary>
/// What the check of the launcher of a project found ([START-LAUNCHER-UPDATE]).
/// </summary>
public enum LauncherUpdateStatus
{
	/// <summary>The project has no launcher, or its launcher is not one that TombIDE made (a program of the user).</summary>
	NotManaged,

	/// <summary>The launcher is the bundled one or newer.</summary>
	UpToDate,

	/// <summary>The launcher was replaced with the bundled one and kept its icons.</summary>
	Updated,

	/// <summary>The launcher is older but could not be replaced; the project opens with it as it is.</summary>
	Failed
}

/// <summary>
/// The outcome of the check of a launcher.
/// </summary>
/// <param name="Status">What happened.</param>
/// <param name="Error">Why the update failed, for <see cref="LauncherUpdateStatus.Failed"/>; otherwise <see langword="null"/>.</param>
public sealed record LauncherUpdateResult(LauncherUpdateStatus Status, Exception? Error = null);

/// <summary>
/// Keeps the launcher of a project (<c>PLAY.exe</c>) as new as the one that TombIDE brings, when the project is opened ([START-LAUNCHER-UPDATE]).
/// </summary>
public interface ILauncherUpdater
{
	/// <summary>
	/// Replaces the launcher of the project with the bundled one when it is a launcher that TombIDE made and is older, and keeps the icons that the user chose for it. It does not throw for a
	/// launcher that cannot be read or replaced: the project opens with the launcher it has.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">A token that cancels the update before the launcher is touched.</param>
	/// <returns>What happened.</returns>
	Task<LauncherUpdateResult> UpdateAsync(Project project, CancellationToken cancellationToken = default);
}

/// <summary>
/// What the update of a launcher needs from the files: the facts that decide it, and the replacement that keeps the icons. The Windows implementation reads the version resource and moves the icons.
/// </summary>
public interface ILauncherFiles
{
	/// <summary>
	/// Gets the original file name of an executable (the version resource), which tells a launcher of TombIDE (<c>launch.exe</c>) from any other program.
	/// </summary>
	/// <param name="file">The executable.</param>
	/// <returns>The name, or <see langword="null"/> when the file has none or cannot be read.</returns>
	string? GetOriginalFileName(string file);

	/// <summary>
	/// Gets the product version of an executable.
	/// </summary>
	/// <param name="file">The executable.</param>
	/// <returns>The version, or <see langword="null"/> when the file has none or cannot be read.</returns>
	Version? GetProductVersion(string file);

	/// <summary>
	/// Replaces a launcher with the bundled one and puts the icons that the launcher had on the new file.
	/// </summary>
	/// <param name="launcher">The launcher of the project.</param>
	/// <param name="bundled">The bundled launcher.</param>
	void ReplaceKeepingIcons(string launcher, string bundled);
}

/// <inheritdoc cref="ILauncherUpdater"/>
public sealed class LauncherUpdater : ILauncherUpdater
{
	private const string OriginalFileName = "launch.exe";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IdeResources _resources;
	private readonly ILauncherFiles _files;
	private readonly IShellChangeNotifier _shell;

	/// <summary>
	/// Creates the updater.
	/// </summary>
	/// <param name="resources">The folders of the program, for the bundled launcher.</param>
	/// <param name="files">The files, for the facts and the replacement.</param>
	/// <param name="shell">The shell, told about the new file so that Explorer refreshes its icon.</param>
	public LauncherUpdater(IdeResources resources, ILauncherFiles files, IShellChangeNotifier shell)
	{
		_resources = resources;
		_files = files;
		_shell = shell;
	}

	/// <inheritdoc/>
	public Task<LauncherUpdateResult> UpdateAsync(Project project, CancellationToken cancellationToken = default)
		=> Task.Run(() => Update(project), cancellationToken);

	private LauncherUpdateResult Update(Project project)
	{
		string? launcher = project.FindLauncher();

		if (launcher is null || !string.Equals(_files.GetOriginalFileName(launcher), OriginalFileName, StringComparison.Ordinal))
			return new LauncherUpdateResult(LauncherUpdateStatus.NotManaged);

		string bundled = _resources.LauncherFile;

		if (!File.Exists(bundled))
			return new LauncherUpdateResult(LauncherUpdateStatus.NotManaged);

		if (_files.GetProductVersion(launcher) is not { } installed || _files.GetProductVersion(bundled) is not { } latest || installed >= latest)
			return new LauncherUpdateResult(LauncherUpdateStatus.UpToDate);

		try
		{
			_files.ReplaceKeepingIcons(launcher, bundled);

			// The new file has the icons of the old one, but Explorer keeps showing the icon that it cached for the old file until the shell is told that the item changed.
			NotifyShell(launcher);

			s_logger.Info("Updated the launcher of the project {0} from {1} to {2}.", project.Name, installed, latest);

			return new LauncherUpdateResult(LauncherUpdateStatus.Updated);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception or NotSupportedException or InvalidDataException)
		{
			// The game may be running from the launcher, or the file is read-only, or the bundled launcher is signed (the icon writer does not strip a signature); the old launcher still works.
			s_logger.Warn(exception, "The launcher of the project {0} could not be updated.", project.Name);

			return new LauncherUpdateResult(LauncherUpdateStatus.Failed, exception);
		}
	}

	private void NotifyShell(string launcher)
	{
		try
		{
			_shell.NotifyItemUpdated(launcher);
		}
		catch (Exception exception) when (exception is Win32Exception or DllNotFoundException or EntryPointNotFoundException)
		{
			// Only the icon in Explorer stays stale; the launcher itself was updated.
			s_logger.Warn(exception, "The shell could not be told that the launcher {0} changed.", launcher);
		}
	}
}
