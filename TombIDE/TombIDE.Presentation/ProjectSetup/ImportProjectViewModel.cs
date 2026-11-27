using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Engines;
using TombIDE.Core.Processes;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Presentation.ProjectSetup;

/// <summary>
/// The Import Project page (plan step 5.3, design V05; [FLOW-IMPORT-PROJECT]): a game folder that has no project file becomes a project. The user picked the game's executable before the page
/// opened (the previous step is a file dialog, so the heading arrow is the only Back); the page shows what the detection found (the engine and its version, the launcher, the script folder),
/// lets the user name the project and choose the levels folder (a suggestion when the folder has none), and offers a backup of the <c>.prj2</c> files, whose game setting the import changes.
/// </summary>
/// <remarks>
/// <para>
/// A folder that has a project file of TombIDE 1.x shows the one-time conversion notice (the original is kept as <c>.trproj.v1.bak</c>): importing then opens that project, which converts it and
/// shows the dismissible notice of the session (step 4.7). A folder that has a project file of this version is opened as it is.
/// </para>
/// </remarks>
public sealed class ImportProjectViewModel : SetupPageViewModelBase
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IProjectImporter _importer;
	private readonly IEngineCatalog _engines;
	private readonly IEnginePackageCatalog _packages;
	private readonly IDialogService _dialogs;
	private readonly IShellPrompts _prompts;
	private readonly IShellStatus _status;
	private readonly IUiDispatcher _dispatcher;
	private readonly SetupErrorText _errors;
	private readonly ObservableCollection<ImportEngineChoice> _engineChoices = [];
	private readonly ObservableCollection<string> _issues = [];

	private ProjectImportPlan? _plan;
	private ExistingProjectFile? _existing;
	private string _executablePath = string.Empty;
	private ImportEngineChoice? _selectedEngine;
	private string _projectName = string.Empty;
	private string _levelsFolder = string.Empty;
	private string _scriptFolder = string.Empty;
	private string _nameError = string.Empty;
	private string _levelsError = string.Empty;
	private string _scriptError = string.Empty;
	private bool _backupLevels = true;
	private string _engineText = string.Empty;
	private string _engineNote = string.Empty;
	private bool _isLoading;
	private int _loads;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="importer">Detects what a folder is and imports it.</param>
	/// <param name="engines">The engines that a project can have.</param>
	/// <param name="packages">The engine packages, whose versions tell whether the engine of the folder is the newest known.</param>
	/// <param name="dialogs">Asks for folders.</param>
	/// <param name="prompts">Tells the user what could not be done.</param>
	/// <param name="status">Where the page tells what it did.</param>
	/// <param name="dispatcher">Brings the progress of the import, which runs on a pool thread, to the UI thread.</param>
	/// <param name="text">The texts.</param>
	/// <param name="shortcuts">The shortcut that the tooltip of Back names.</param>
	public ImportProjectViewModel(
		IProjectImporter importer,
		IEngineCatalog engines,
		IEnginePackageCatalog packages,
		IDialogService dialogs,
		IShellPrompts prompts,
		IShellStatus status,
		IUiDispatcher dispatcher,
		Localizer text,
		IShortcutTexts shortcuts)
		: base(text, shortcuts, [text["TombIDE.Shell.ImportProject.Title"]])
	{
		_importer = importer;
		_engines = engines;
		_packages = packages;
		_dialogs = dialogs;
		_prompts = prompts;
		_status = status;
		_dispatcher = dispatcher;
		_errors = new SetupErrorText(text);

		EngineChoices = new ReadOnlyObservableCollection<ImportEngineChoice>(_engineChoices);
		Issues = new ReadOnlyObservableCollection<string>(_issues);
		BrowseLevelsCommand = new AsyncRelayCommand(BrowseLevelsAsync, () => IsIdle && CanEditProject);
		BrowseScriptCommand = new AsyncRelayCommand(BrowseScriptAsync, () => IsIdle && CanEditProject);
		ImportCommand = new AsyncRelayCommand(ImportAsync, () => IsIdle && CanImport);
		CancelCommand = new RelayCommand(CancelOrLeave);
	}

	/// <summary>Gets the engines that the files leave, when the detection could not tell which one the folder has; empty when it knows.</summary>
	public ReadOnlyObservableCollection<ImportEngineChoice> EngineChoices { get; }

	/// <summary>Gets what the user has to look at: the detection found something missing.</summary>
	public ReadOnlyObservableCollection<string> Issues { get; }

	/// <summary>Gets a value indicating whether the detection found something that the user has to look at.</summary>
	public bool HasIssues => _issues.Count > 0;

	/// <summary>Gets a value indicating whether the page is reading the folder.</summary>
	public bool IsLoading
	{
		get => _isLoading;
		private set => SetProperty(ref _isLoading, value);
	}

	/// <summary>Gets the path of the program that the user picked: "Game's .exe path".</summary>
	public string ExecutablePath => _executablePath;

	/// <summary>Gets the file that launches the game: the launcher of the folder, or the engine executable; "Launcher file location".</summary>
	public string LauncherPath => _plan?.Detected.Launcher ?? string.Empty;

	/// <summary>Gets the project folder.</summary>
	public string ProjectFolder => _plan?.Detected.Root ?? string.Empty;

	/// <summary>Gets the engine and its version as the detection found them: "TombEngine 1.9.1.0".</summary>
	public string EngineText
	{
		get => _engineText;
		private set => SetProperty(ref _engineText, value);
	}

	/// <summary>Gets the muted line under the engine ("2.0.2.0 is available; the import does not update."), or an empty text.</summary>
	public string EngineNote
	{
		get => _engineNote;
		private set => SetProperty(ref _engineNote, value);
	}

	/// <summary>Gets a value indicating whether the user chooses the engine, because the files do not tell it.</summary>
	public bool MustChooseEngine => _engineChoices.Count > 1;

	/// <summary>Gets or sets the engine that the user chose, for a folder whose engine could not be told.</summary>
	public ImportEngineChoice? SelectedEngine
	{
		get => _selectedEngine;
		set
		{
			if (SetProperty(ref _selectedEngine, value))
				Revalidate();
		}
	}

	/// <summary>Gets or sets the name of the project.</summary>
	public string ProjectName
	{
		get => _projectName;
		set
		{
			if (SetProperty(ref _projectName, value))
				Revalidate();
		}
	}

	/// <summary>Gets what is wrong with the name, or an empty text.</summary>
	public string NameError
	{
		get => _nameError;
		private set
		{
			if (SetProperty(ref _nameError, value))
				OnPropertyChanged(nameof(HasNameError));
		}
	}

	/// <summary>Gets a value indicating whether the name has an error.</summary>
	public bool HasNameError => _nameError.Length > 0;

	/// <summary>Gets or sets the levels folder.</summary>
	public string LevelsFolder
	{
		get => _levelsFolder;
		set
		{
			if (SetProperty(ref _levelsFolder, value))
				Revalidate();
		}
	}

	/// <summary>Gets the muted line under the levels folder: it is suggested because none was found (it is made on import), or it is the folder that exists.</summary>
	public string LevelsNote => _plan is null ? string.Empty : _plan.LevelsFolderIsSuggested ? Text["TombIDE.Shell.ImportProject.Levels.Suggested"] : Text["TombIDE.Shell.ImportProject.Levels.Found"];

	/// <summary>Gets what is wrong with the levels folder, or an empty text.</summary>
	public string LevelsError
	{
		get => _levelsError;
		private set
		{
			if (SetProperty(ref _levelsError, value))
				OnPropertyChanged(nameof(HasLevelsError));
		}
	}

	/// <summary>Gets a value indicating whether the levels folder has an error.</summary>
	public bool HasLevelsError => _levelsError.Length > 0;

	/// <summary>Gets a value indicating whether the user chooses the script folder (the engine allows it); otherwise the folder is fixed and shown as text.</summary>
	public bool CanChooseScript => _plan is { ScriptFolderIsFixed: false };

	/// <summary>Gets or sets the script folder of an engine whose script folder the user chooses.</summary>
	public string ScriptFolder
	{
		get => _scriptFolder;
		set
		{
			if (SetProperty(ref _scriptFolder, value))
				Revalidate();
		}
	}

	/// <summary>Gets the script folder as text: the folder that was found, which is fixed for the engine; or a statement that none was found.</summary>
	public string ScriptText => _plan?.ScriptFolder ?? Text["TombIDE.Shell.ImportProject.Script.NotFound"];

	/// <summary>Gets the muted line under the script folder.</summary>
	public string ScriptNote => _plan is null ? string.Empty : _plan.ScriptFolderIsFixed ? Text.Format("TombIDE.Shell.ImportProject.Script.Fixed", EngineName) : Text["TombIDE.Shell.ImportProject.Script.Choose"];

	/// <summary>Gets what is wrong with the script folder, or an empty text.</summary>
	public string ScriptError
	{
		get => _scriptError;
		private set
		{
			if (SetProperty(ref _scriptError, value))
				OnPropertyChanged(nameof(HasScriptError));
		}
	}

	/// <summary>Gets a value indicating whether the script folder has an error.</summary>
	public bool HasScriptError => _scriptError.Length > 0;

	/// <summary>Gets a value indicating whether the folder has <c>.prj2</c> files: the backup option is offered.</summary>
	public bool HasLevelFiles => _plan is { BackupFolder: not null };

	/// <summary>Gets or sets a value indicating whether the <c>.prj2</c> files are copied into a backup folder before their game setting changes.</summary>
	public bool BackupLevels
	{
		get => _backupLevels;
		set
		{
			if (SetProperty(ref _backupLevels, value))
				OnPropertyChanged(nameof(BackupNote));
		}
	}

	/// <summary>Gets the muted line under the backup option: how many files change and where the backup goes.</summary>
	public string BackupNote => _plan is null
		? string.Empty
		: _plan.BackupFolder is { } folder
			? Text.Format(_backupLevels ? "TombIDE.Shell.ImportProject.Backup.NoteOn" : "TombIDE.Shell.ImportProject.Backup.NoteOff", _plan.Prj2FileCount, EngineName, folder)
			: Text["TombIDE.Shell.ImportProject.Backup.None"];

	/// <summary>Gets the notice of a project file of TombIDE 1.x that the import converts (design V05), or <see langword="null"/>.</summary>
	public ImportNoticeViewModel? Notice { get; private set; }

	/// <summary>Gets a value indicating whether the folder has a project file already: the import opens it instead of making a new one, and the form is read only.</summary>
	public bool HasExistingProject => _existing is not null;

	/// <summary>Gets a value indicating whether the form can be edited: the folder has no project file.</summary>
	public bool CanEditProject => !HasExistingProject && _plan is not null;

	/// <summary>Gets the text of the primary button: "Import TombEngine Project".</summary>
	public string ImportButtonText => Text.Format(HasExistingProject ? "TombIDE.Shell.ImportProject.OpenButton" : "TombIDE.Shell.ImportProject.ImportButton", EngineName);

	/// <summary>Gets a value indicating whether Import can run.</summary>
	public bool CanImport => _plan is not null && !_isLoading && (HasExistingProject || FormIsValid());

	/// <summary>Gets the display name of the engine that the import uses, or an empty text.</summary>
	public string EngineName => ChosenEngine()?.DisplayName ?? string.Empty;

	/// <summary>Asks for the levels folder.</summary>
	public IAsyncRelayCommand BrowseLevelsCommand { get; }

	/// <summary>Asks for the script folder of an engine whose script folder the user chooses.</summary>
	public IAsyncRelayCommand BrowseScriptCommand { get; }

	/// <summary>Imports the project (or opens the project file that the folder has).</summary>
	public IAsyncRelayCommand ImportCommand { get; }

	/// <summary>Cancels the import that runs, or leaves the page.</summary>
	public ICommand CancelCommand { get; }

	/// <summary>
	/// Looks at the folder of a game program and fills the page.
	/// </summary>
	/// <param name="executablePath">The program that the user picked.</param>
	/// <returns>A task that ends when the page shows what the detection found.</returns>
	public async Task LoadAsync(string executablePath)
	{
		_executablePath = Path.GetFullPath(executablePath);

		// The newest read wins: a read that finishes after a newer one started changes nothing.
		int load = ++_loads;

		IsLoading = true;

		try
		{
			string folder = ImportFolderResolver.ProjectFolderOf(_executablePath);
			(ProjectImportPlan plan, IReadOnlyList<ExistingProjectFile> files) = await Task.Run(() => (_importer.Plan(folder), ImportFolderResolver.FindProjectFiles(folder)));
			EngineOffers offers = await _packages.GetOffersAsync();

			if (load != _loads)
				return;

			Apply(plan, files.Count > 0 ? files[0] : null, offers);
			Revalidate();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectSetupException or PackageException)
		{
			s_logger.Warn(exception, "The folder of {0} could not be read for an import.", executablePath);

			ShowSummary(_errors.Describe(exception), string.Empty, isError: true);
		}
		finally
		{
			if (load == _loads)
			{
				IsLoading = false;

				RefreshAll();
			}
		}
	}

	/// <inheritdoc/>
	protected override void OnBusyChanged()
	{
		BrowseLevelsCommand.NotifyCanExecuteChanged();
		BrowseScriptCommand.NotifyCanExecuteChanged();
		ImportCommand.NotifyCanExecuteChanged();
	}

	private void Apply(ProjectImportPlan plan, ExistingProjectFile? existing, EngineOffers offers)
	{
		_plan = plan;
		_existing = existing;
		_projectName = plan.Name;
		_levelsFolder = plan.LevelsFolder;
		_scriptFolder = plan.ScriptFolder ?? string.Empty;

		_engineChoices.Clear();
		_issues.Clear();

		string[] ids = [.. plan.Engines];

		if (ids.Length > 1)
		{
			foreach (string id in ids)
				_engineChoices.Add(new ImportEngineChoice(id, _engines.Get(id).DisplayName));
		}

		// The files do not tell the engine, so none is chosen for the user: Import waits for the choice.
		_selectedEngine = null;

		// A folder without a levels folder is not a problem: the page suggests one, and says so.
		foreach (DetectionIssue issue in plan.Detected.Issues.Where(static issue => issue != DetectionIssue.LevelsFolderNotFound))
			_issues.Add(Text["TombIDE.Shell.ImportProject.Issue." + issue]);

		UpdateEngineText(plan, offers);
		Notice = existing is { Format: ProjectFileFormat.LegacyXml } legacy ? CreateNotice(legacy.Path) : null;

		Heading.Detail = Text.Format("TombIDE.Shell.ImportProject.Detected", EngineText, plan.Detected.Root);
	}

	private void UpdateEngineText(ProjectImportPlan plan, EngineOffers offers)
	{
		EngineDefinition? engine = ChosenEngine();

		if (engine is null)
		{
			EngineText = plan.Engines.Count > 1 ? Text["TombIDE.Shell.ImportProject.Engine.Choose"] : Text["TombIDE.Shell.ImportProject.Engine.None"];
			EngineNote = string.Empty;

			return;
		}

		Version version = ReadVersion(engine, plan.Detected.Root);
		bool known = version != InstalledVersionReader.Unknown && engine.Features.ShowsVersionNumber;

		EngineText = known ? engine.DisplayName + " " + version : engine.DisplayName;

		// The page tells when the package that this IDE offers is newer; importing never updates the engine (the update is a page of its own).
		Version? newest = offers.Offers.FirstOrDefault(offer => ReferenceEquals(offer.Engine, engine))?.Package?.Version;

		EngineNote = known && newest is not null && newest > version ? Text.Format("TombIDE.Shell.ImportProject.Engine.Newer", newest) : string.Empty;
	}

	private static Version ReadVersion(EngineDefinition engine, string root)
	{
		try
		{
			return InstalledVersionReader.Read(engine, ProjectStructure.Read(root).EngineRoot);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or FormatException)
		{
			return InstalledVersionReader.Unknown;
		}
	}

	private ImportNoticeViewModel CreateNotice(string file)
	{
		string name = Path.GetFileName(file);

		return new ImportNoticeViewModel(Text["TombIDE.Shell.ImportProject.Notice.Title"], Text.Format("TombIDE.Shell.ImportProject.Notice.Body", name, name + ".v1.bak"), Text["TombIDE.Shell.ImportProject.Notice.Note"]);
	}

	private EngineDefinition? ChosenEngine()
	{
		if (_plan is null)
			return null;

		if (_plan.Engines.Count == 1)
			return _engines.Get(_plan.Engines[0]);

		return _selectedEngine is { } choice ? _engines.Get(choice.Id) : null;
	}

	private bool FormIsValid()
		=> ChosenEngine() is not null && _nameError.Length == 0 && _projectName.Trim().Length > 0 && _levelsError.Length == 0 && _scriptError.Length == 0 && _plan?.Detected.Engine.Outcome != DetectionOutcome.NotFound;

	// Every change ends here: the problem under each field, the summary line and what the buttons can do.
	private void Revalidate()
	{
		if (_plan is null)
			return;

		string name = _projectName.Trim();

		NameError = name.Length > 0 && ProjectNameRules.IsReserved(name) ? Text.Format("TombIDE.Shell.NewProject.Name.Reserved", name) : string.Empty;

		string? levelsProblem = SetupFolderRules.CheckFolderPath(_levelsFolder, Text);

		if (levelsProblem is null && Project.LevelsFolderHoldsProject(_levelsFolder.Trim(), _plan.Detected.Root))
			levelsProblem = Text["TombIDE.Shell.ImportProject.Levels.HoldsProject"];

		LevelsError = levelsProblem ?? string.Empty;

		ScriptError = !CanChooseScript ? string.Empty
			: _scriptFolder.Trim().Length == 0 ? Text["TombIDE.Shell.ImportProject.Script.Required"]
			: !Directory.Exists(_scriptFolder.Trim()) ? Text.Format("TombIDE.Shell.Setup.Error.FolderMissing", _scriptFolder.Trim())
			: string.Empty;

		UpdateEngineTextForChoice();
		UpdateSummary();

		RefreshAll();
	}

	private void UpdateEngineTextForChoice()
	{
		if (_plan is null)
			return;

		EngineDefinition? engine = ChosenEngine();

		if (engine is not null && _plan.Engines.Count > 1)
			EngineText = engine.DisplayName;
	}

	private void UpdateSummary()
	{
		if (_plan is null)
			return;

		if (_existing is { } existing)
		{
			ShowSummary(Text.Format(existing.Format == ProjectFileFormat.LegacyXml ? "TombIDE.Shell.ImportProject.Summary.Convert" : "TombIDE.Shell.ImportProject.Summary.Open", Path.GetFileName(existing.Path)), "Misc/tick");

			return;
		}

		string file = Path.Combine(_plan.Detected.Root, ProjectFileNames.FileNameFor(_projectName.Trim().Length > 0 ? _projectName.Trim() : _plan.Name));

		ShowSummary(Text.Format("TombIDE.Shell.ImportProject.Summary.Create", file), "Misc/tick");
	}

	private void RefreshAll()
	{
		OnPropertyChanged(string.Empty);

		BrowseLevelsCommand.NotifyCanExecuteChanged();
		BrowseScriptCommand.NotifyCanExecuteChanged();
		ImportCommand.NotifyCanExecuteChanged();
	}

	private async Task BrowseLevelsAsync()
	{
		string? folder = await PickFolderAsync(_levelsFolder, Text["TombIDE.Shell.ImportProject.Levels.PickerTitle"]);

		if (folder is not null)
			LevelsFolder = folder;
	}

	private async Task BrowseScriptAsync()
	{
		string? folder = await PickFolderAsync(_scriptFolder, Text["TombIDE.Shell.ImportProject.Script.PickerTitle"]);

		if (folder is not null)
			ScriptFolder = folder;
	}

	private async Task<string?> PickFolderAsync(string initial, string title)
	{
		string? start = string.IsNullOrWhiteSpace(initial) ? ProjectFolder : ProjectRelocation.FindNearestExistingFolder(initial);
		PickerResult picked = await _dialogs.PickFolderAsync(Shell, FolderPickerOptions.Default with { Title = title, InitialFolderPath = start });

		return picked.FirstPath;
	}

	private async Task ImportAsync()
	{
		if (_plan is not { } plan)
			return;

		// A folder that has a project file is a project already: opening it converts a file of TombIDE 1.x, and the session shows the notice of that.
		if (_existing is { } existing)
		{
			_ = await Shell.OpenProjectAsync(existing.Path);

			return;
		}

		EngineDefinition? engine = ChosenEngine();

		if (engine is null)
			return;

		var request = new ImportProjectRequest
		{
			Detected = plan.Detected,
			Name = _projectName.Trim(),
			Engine = engine.Id,
			LevelsFolder = Path.GetFullPath(_levelsFolder.Trim()),
			ScriptFolder = CanChooseScript ? Path.GetFullPath(_scriptFolder.Trim()) : null,
			BackupLevels = HasLevelFiles && _backupLevels
		};

		CancellationToken token = BeginOperation();

		_status.Report(Text.Format("TombIDE.Shell.ImportProject.Status.Importing", request.Name));

		try
		{
			ProjectImportResult result = await _importer.ImportAsync(request, new DispatchedProgress(this), token);

			ShellOpenOutcome outcome = await Shell.OpenProjectAsync(result.Project.FilePath);

			if (outcome.IsOpen)
				_status.Report(Text.Format("TombIDE.Shell.ImportProject.Status.Imported", result.Project.Name, result.Prj2FilesUpdated));

			if (result.Failures.Count > 0)
				await _prompts.ShowInformationAsync(Text["TombIDE.Shell.Title"], Text.Format("TombIDE.Shell.ImportProject.Failures", result.Failures.Count, string.Join(Environment.NewLine, result.Failures.Take(10).Select(static failure => Path.GetFileName(failure.FilePath)))));
		}
		catch (OperationCanceledException)
		{
			_status.Report(Text.Format("TombIDE.Shell.ImportProject.Status.Canceled", request.Name));
			UpdateSummary();
		}
		catch (Exception exception) when (exception is ProjectSetupException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "Importing {0} failed.", request.Name);

			_status.Report(Text.Format("TombIDE.Shell.ImportProject.Status.Failed", request.Name));
			ShowSummary(_errors.Describe(exception), string.Empty, isError: true);
		}
		finally
		{
			EndOperation();
		}
	}

	private void ReportProgress(ProjectImportProgress progress)
		=> _dispatcher.Post(() =>
		{
			Progress = progress.Total == 0 ? 0.0 : (double)progress.Processed / progress.Total;
			ProgressText = Text.Format("TombIDE.Shell.ImportProject.Progress", progress.Processed, progress.Total);
		});

	private sealed class DispatchedProgress(ImportProjectViewModel page) : IProgress<ProjectImportProgress>
	{
		public void Report(ProjectImportProgress value)
			=> page.ReportProgress(value);
	}
}

/// <summary>
/// An engine that the files of a folder leave, for the user to choose from.
/// </summary>
/// <param name="Id">The id of the engine.</param>
/// <param name="Name">The display name of the engine.</param>
public sealed record ImportEngineChoice(string Id, string Name);

/// <summary>
/// The notice of the Import Project page about the project file of TombIDE 1.x in the folder (design V05, "One-time conversion"): what importing does and how to go back.
/// </summary>
/// <param name="Title">The title.</param>
/// <param name="Body">What the import does to the file.</param>
/// <param name="Note">The muted line: TombIDE 1.x cannot open the converted file, and how to go back.</param>
public sealed record ImportNoticeViewModel(string Title, string Body, string Note);
