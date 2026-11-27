using Nickelony.Toolkit.Localization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Launching;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;
using TombIDE.Presentation.Shell.Studio;

namespace TombIDE.Presentation.Shell.Loading;

/// <summary>
/// What a project does before it can be used (design V08, [SHELL-STARTUP-LOAD], [START-LAUNCHER-UPDATE]): it checks the launcher, completes the files that the engine needs, and lets the studio
/// start, one step after another, and tells the loading surface where it is. What it found (a launcher that was updated, a project file that was converted) goes to the status bar and never
/// interrupts. A step that fails is logged and the project opens without it; only Cancel stops the start.
/// </summary>
public sealed class SessionStartup
{
	private const string ReadStepId = "read";
	private const string ConvertStepId = "convert";
	private const string LauncherStepId = "launcher";
	private const string FilesStepId = "files";
	private const string StudioStepId = "studio";

	private readonly ProjectSession _session;
	private readonly IProjectPreparation _preparation;
	private readonly ILauncherUpdater _launcher;
	private readonly IShellStatus _status;
	private readonly Localizer _text;
	private readonly CancellationTokenSource _cancellation = new();

	/// <summary>
	/// Creates the start of a session.
	/// </summary>
	/// <param name="session">The session.</param>
	/// <param name="hasStudio">Whether the project starts a studio, which is the last step.</param>
	/// <param name="preparation">Completes the files that the engine needs.</param>
	/// <param name="launcher">Keeps the launcher of the project as new as the bundled one.</param>
	/// <param name="starter">Starts the file explorer, for the backup of a converted project file.</param>
	/// <param name="status">The status bar, which the reports go to.</param>
	/// <param name="text">The texts.</param>
	public SessionStartup(ProjectSession session, bool hasStudio, IProjectPreparation preparation, ILauncherUpdater launcher, IProgramStarter starter, IShellStatus status, Localizer text)
	{
		_session = session;
		_preparation = preparation;
		_launcher = launcher;
		_status = status;
		_text = text;

		string? backup = session.Migration is { IsAlreadyMigrated: false, BackupFilePath: { } file } ? file : null;

		if (backup is not null)
		{
			Notice = new ConversionNoticeViewModel(
				text["TombIDE.Shell.Loading.Converted.Title"],
				text.Format("TombIDE.Shell.Loading.Converted.Body", Path.GetFileName(backup)),
				text["TombIDE.Shell.Loading.Converted.ShowBackup"],
				text["TombIDE.Shell.Loading.Converted.Dismiss"],
				() => starter.Start("explorer.exe", ["/select,\"" + backup + "\""]));
		}

		List<StartupStepViewModel> steps = [new(ReadStepId, text["TombIDE.Shell.Loading.Steps.Read"])];

		if (Notice is not null)
			steps.Add(new(ConvertStepId, text["TombIDE.Shell.Loading.Steps.Convert"], text["TombIDE.Shell.Loading.Steps.ConvertDetail"]));

		steps.Add(new(LauncherStepId, text["TombIDE.Shell.Loading.Steps.Launcher"]));
		steps.Add(new(FilesStepId, text["TombIDE.Shell.Loading.Steps.Files"]));

		if (hasStudio)
			steps.Add(new(StudioStepId, text["TombIDE.Shell.Loading.Steps.Studio"], text["TombIDE.Shell.Loading.Steps.StudioDetail"]));

		Project project = session.Project;

		Loading = new LoadingViewModel(
			text.Format("TombIDE.Shell.Loading.Title", project.Name),
			text.Format("TombIDE.Shell.Loading.Subtitle", project.Root, project.Engine.DisplayName),
			project.FindLauncher() ?? project.FindEngineExecutable(),
			steps,
			text["TombIDE.Shell.Loading.Current.Read"],
			() => CancelRequested?.Invoke(this, EventArgs.Empty));
	}

	/// <summary>Raised when the user asks to cancel the start. The shell closes the project and goes back to the start page.</summary>
	public event EventHandler? CancelRequested;

	/// <summary>Gets the loading surface.</summary>
	public LoadingViewModel Loading { get; }

	/// <summary>
	/// Gets the notice that the project file was converted (and where the backup is), or <see langword="null"/> when the open changed nothing. It is not part of the loading surface and asks for
	/// nothing: the first page of the session shows it and the user dismisses it when they have read it.
	/// </summary>
	public ConversionNoticeViewModel? Notice { get; }

	/// <summary>Gets a value indicating whether the start was canceled.</summary>
	public bool IsCanceled => _cancellation.IsCancellationRequested;

	/// <summary>
	/// Stops the steps that have not run yet.
	/// </summary>
	public void Cancel()
		=> _cancellation.Cancel();

	/// <summary>
	/// Runs the steps.
	/// </summary>
	/// <returns>A task that ends when the files are ready; a canceled start ends it early.</returns>
	public async Task RunAsync()
	{
		Complete(ReadStepId);

		if (Find(ConvertStepId) is { } convert)
		{
			Complete(convert.Id);

			_status.Report(_text.Format("TombIDE.Shell.Loading.Converted.Status", _session.DisplayName, Path.GetFileName(_session.Migration?.BackupFilePath ?? string.Empty)));
		}

		_cancellation.Token.ThrowIfCancellationRequested();

		await CheckLauncherAsync();

		_cancellation.Token.ThrowIfCancellationRequested();

		Begin(FilesStepId, "TombIDE.Shell.Loading.Current.Files");

		await _preparation.PrepareAsync(_session, _cancellation.Token);

		Complete(FilesStepId);

		// The studio is started by the view when its region exists, and it continues in the background; the step is done when the files that it needs are.
		if (Find(StudioStepId) is { } studio)
			Complete(studio.Id);
	}

	private async Task CheckLauncherAsync()
	{
		Begin(LauncherStepId, "TombIDE.Shell.Loading.Current.Launcher");

		LauncherUpdateResult result = await _launcher.UpdateAsync(_session.Project, _cancellation.Token);

		string name = _session.DisplayName;

		switch (result.Status)
		{
			case LauncherUpdateStatus.Updated:
				_status.Report(_text.Format("TombIDE.Shell.Loading.Launcher.UpdatedStatus", name));
				Complete(LauncherStepId, _text["TombIDE.Shell.Loading.Launcher.Updated"]);
				break;

			case LauncherUpdateStatus.Failed:
				_status.Report(_text.Format("TombIDE.Shell.Loading.Launcher.FailedStatus", name, result.Error?.Message ?? string.Empty));
				Complete(LauncherStepId, _text["TombIDE.Shell.Loading.Launcher.Failed"]);
				break;

			case LauncherUpdateStatus.UpToDate:
				Complete(LauncherStepId, _text["TombIDE.Shell.Loading.Launcher.UpToDate"]);
				break;

			default:
				Complete(LauncherStepId);
				break;
		}
	}

	private StartupStepViewModel? Find(string id)
		=> Loading.Steps.FirstOrDefault(step => step.Id == id);

	private void Begin(string id, string currentTextKey)
	{
		if (Find(id) is { } step)
			Loading.Begin(step, _text[currentTextKey]);
	}

	private void Complete(string id, string? detail = null)
	{
		if (Find(id) is { } step)
			Loading.Complete(step, detail ?? step.Detail);
	}
}
