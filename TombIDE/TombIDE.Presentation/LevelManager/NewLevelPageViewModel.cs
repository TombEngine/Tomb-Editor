using CommunityToolkit.Mvvm.Input;
using NLog;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// The New Level page: "Level Manager &gt; New Level", a sub-page of the Level Manager with the name of the level, the name of its data file, the
/// shared Script section, a line that says what Create will do, and Cancel and Create in the footer. After Create the page goes back to the list with the new level selected, and the status bar
/// says that the level was created; Back and Cancel go back without a change.
/// </summary>
public sealed class NewLevelPageViewModel : LevelFormViewModelBase
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="session">The project that the level is created in.</param>
	/// <param name="services">What the page needs from the application.</param>
	public NewLevelPageViewModel(ProjectSessionViewModel session, LevelManagerServices services)
		: base(session, services, "TombIDE.Shell.LevelManager.New.Title")
	{
		CreateCommand = new AsyncRelayCommand(CreateAsync, () => CanSubmit);

		// The name that the page starts with is the first one of "New Level", "New Level 2", ... that the project does not list.
		LevelName = SuggestName(session.Session.Project);
	}

	/// <summary>Creates the level.</summary>
	public IAsyncRelayCommand CreateCommand { get; }

	/// <inheritdoc/>
	public override string SubmitText => Text["TombIDE.Shell.LevelManager.New.Create"];

	/// <inheritdoc/>
	public override bool CanSubmit => IsIdle && NamesAreValid;

	/// <inheritdoc/>
	protected override string CheckName(string name)
	{
		string problem = base.CheckName(name);

		if (problem.Length > 0)
			return problem;

		string folder = LevelFolders.GetFolder(CurrentProject(), name);

		return LevelFolders.IsAvailable(folder) ? string.Empty : Errors.Describe(new LevelOperationException(LevelProblem.FolderNotEmpty, folder, string.Empty));
	}

	/// <inheritdoc/>
	protected override void UpdateSummary()
	{
		if (IsBusy)
			return;

		string name = LevelNames.ValidateName(LevelName) ?? string.Empty;

		if (name.Length == 0 || DataFileName.Length == 0)
		{
			SummaryText = string.Empty;

			return;
		}

		Project project = CurrentProject();
		string file = Path.GetRelativePath(project.Root, Path.Combine(project.LevelsDirectory, name, DataFileName + Prj2Files.Extension));

		ShowSummary(Text.Format("TombIDE.Shell.LevelManager.New.Summary", file, project.Engine.DisplayName), "Misc/tick");
	}

	/// <inheritdoc/>
	protected override void OnValidated()
		=> CreateCommand.NotifyCanExecuteChanged();

	/// <inheritdoc/>
	protected override void OnBusyChanged()
	{
		OnPropertyChanged(nameof(CanSubmit));

		CreateCommand.NotifyCanExecuteChanged();
	}

	private static string SuggestName(Project project)
	{
		const string baseName = "New Level";
		string name = baseName;

		for (int number = 2; project.Document.Levels.Any(level => string.Equals(level.Name, name, StringComparison.OrdinalIgnoreCase)) || Directory.Exists(Path.Combine(project.LevelsDirectory, name)); number++)
			name = baseName + " " + number;

		return name;
	}

	private async Task CreateAsync()
	{
		if (!CanSubmit || Session.RefuseWhileBusy(Services.Status, Text))
			return;

		ScriptChoice script = Script.GetChoice();
		string name = LevelNames.ValidateName(LevelName) ?? LevelName.Trim();
		var request = new NewLevelRequest
		{
			Name = LevelName,
			DataFileName = DataFileName,
			GenerateScript = script.Generate,
			AmbientSoundId = script.AmbientSoundId,
			EnableHorizon = script.EnableHorizon
		};

		CancellationToken token = BeginOperation();

		ProgressText = Text.Format("TombIDE.Shell.LevelManager.New.Progress", name);

		Services.Status.Report(Text.Format("TombIDE.Shell.LevelManager.New.Status.Creating", name));

		try
		{
			LevelCreationResult result = await Services.Creator.CreateAsync(CurrentProject, request, token);

			await RegisterInScriptsAsync(result.Registration, result.Level.Name);
			await ShowInListAsync(result.Level);

			Services.Status.Report(Text.Format("TombIDE.Shell.LevelManager.New.Status.Created", result.Level.Name));
		}
		catch (OperationCanceledException)
		{
			Services.Status.Report(Text.Format("TombIDE.Shell.LevelManager.New.Status.Canceled", name));

			UpdateSummary();
		}
		catch (Exception exception) when (exception is LevelOperationException or IOException or UnauthorizedAccessException or ProjectFileException)
		{
			s_logger.Warn(exception, "Creating the level {0} failed.", name);

			Services.Status.ReportFailure(Text.Format("TombIDE.Shell.LevelManager.New.Status.Failed", name));

			ShowSummary(Errors.Describe(exception), string.Empty, isError: true);
		}
		finally
		{
			EndOperation();
		}
	}
}
