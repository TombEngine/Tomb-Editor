using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Settings;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// The details pane of the Level Manager: the <c>.prj2</c> file that the selected level opens, chosen in a grid of its files,
/// and the resources of that file (textures, wads, imported geometry). The choice is written to the project file at once, as the legacy IDE did; there is no Apply button.
/// </summary>
/// <remarks>
/// The choice goes through the project of the session as it is when the write has its turn. The resources are only read while the Resources tab is shown, and again when the level or its main
/// file changes while it is.
/// </remarks>
public sealed class LevelDetailsViewModel : ObservableObject
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	// The tools of the suite and the programs of the engines open projects and games, not the resources of a level.
	private static readonly string[] s_programsWithoutResources = ["TombEditor.exe", "WadTool.exe", "SoundTool.exe", "TombIDE.exe", "NG_Center.exe", "tomb4.exe", "PCTomb5.exe"];

	private readonly LevelListViewModel _list;
	private readonly ProjectSessionViewModel _session;
	private readonly LevelManagerServices _services;
	private readonly Localizer _text;
	private readonly ObservableCollection<Prj2FileRowViewModel> _files = [];
	private readonly ObservableCollection<LevelResourceGroupViewModel> _groups = [];
	private readonly ObservableCollection<ResourceProgramViewModel> _programs = [];

	private LevelRowViewModel? _level;
	private bool _useLatestFile = true;
	private bool _showAllFiles;
	private Prj2FileRowViewModel? _selectedFile;
	private bool _isLoading;
	private bool _isResourcesTab;
	private bool _isLoadingResources;
	private bool _hasResources;
	private int _resourceLoads;
	private int _running;

	/// <summary>
	/// Creates the pane.
	/// </summary>
	/// <param name="list">The list whose selected level the pane shows.</param>
	/// <param name="session">The project.</param>
	/// <param name="services">What the pane needs from the application.</param>
	public LevelDetailsViewModel(LevelListViewModel list, ProjectSessionViewModel session, LevelManagerServices services)
	{
		_list = list;
		_session = session;
		_services = services;
		_text = services.Text;

		Files = new ReadOnlyObservableCollection<Prj2FileRowViewModel>(_files);
		ResourceGroups = new ReadOnlyObservableCollection<LevelResourceGroupViewModel>(_groups);

		ResourcePrograms = new ReadOnlyObservableCollection<ResourceProgramViewModel>(_programs);

		OpenResourceCommand = new RelayCommand<LevelResourceViewModel>(OpenResource, static resource => resource is { Exists: true });
		OpenContainingFolderCommand = new RelayCommand<LevelResourceViewModel>(OpenContainingFolder, static resource => resource is not null);
		OpenWithCommand = new RelayCommand<LevelResourceViewModel>(OpenWith, static resource => resource is { Exists: true });

		list.SelectionChanged += (_, _) => OnSelectionChanged();
		list.LevelsChanged += (_, _) => OnSelectionChanged();
	}

	/// <summary>Gets the <c>.prj2</c> files that the grid shows: the files of the level, and its backups while they are asked for.</summary>
	public ReadOnlyObservableCollection<Prj2FileRowViewModel> Files { get; }

	/// <summary>Gets the groups of the Resources tab.</summary>
	public ReadOnlyObservableCollection<LevelResourceGroupViewModel> ResourceGroups { get; }

	/// <summary>Gets the programs of the sidebar that a resource can be opened with, as <see cref="LoadResourceProgramsAsync"/> read them last.</summary>
	public ReadOnlyObservableCollection<ResourceProgramViewModel> ResourcePrograms { get; }

	/// <summary>Gets a value indicating whether a level is selected.</summary>
	public bool HasSelection => _level is not null;

	/// <summary>Gets a value indicating whether no level is selected: the pane says what it will show.</summary>
	public bool HasNoSelection => _level is null;

	/// <summary>Gets a value indicating whether the tree of resources is shown: it is not while the file is read, and a level that names none says so instead.</summary>
	public bool ShowsResourceTree => !_isLoadingResources && _hasResources;

	/// <summary>Gets the title of the pane's header band: "Selected level: Root Cellars", or "Selected level" when none is selected.</summary>
	public string HeaderText => _level is { } level ? _text.Format("TombIDE.Shell.LevelManager.Details.Header", level.Name) : _text["TombIDE.Shell.LevelManager.Details.HeaderNone"];

	/// <summary>Gets or sets a value indicating whether the level opens the <c>.prj2</c> file that was changed last (the choice that follows the work of the level editor).</summary>
	public bool UseLatestFile
	{
		get => _useLatestFile;
		set
		{
			if (!SetProperty(ref _useLatestFile, value))
				return;

			OnPropertyChanged(nameof(UseSpecificFile));
			OnPropertyChanged(nameof(CanChooseFile));

			if (!_isLoading && value)
			{
				// The grid has no choice while the level follows the latest file; it shows the choice again when the level reads back.
				_ = SetProperty(ref _selectedFile, null, nameof(SelectedFile));
				_ = ChooseFileAsync(null);
			}
			else if (!_isLoading)
				_ = ChooseFileAsync(_selectedFile?.Name ?? (_level is { } row ? LevelFiles.FindLatest(row.Level) : null));
		}
	}

	/// <summary>Gets or sets a value indicating whether the level opens the file that the user chose from the grid (the other radio button).</summary>
	public bool UseSpecificFile
	{
		get => !_useLatestFile;
		set => UseLatestFile = !value;
	}

	/// <summary>Gets a value indicating whether the grid can be used: the level opens a file that the user chooses.</summary>
	public bool CanChooseFile => HasSelection && !_useLatestFile && _running == 0;

	/// <summary>Gets or sets a value indicating whether the backups of the level editor are listed.</summary>
	public bool ShowAllFiles
	{
		get => _showAllFiles;
		set
		{
			if (!SetProperty(ref _showAllFiles, value))
				return;

			if (!_isLoading)
				LoadFiles();
		}
	}

	/// <summary>Gets or sets the file of the grid that the level opens (while the choice is a specific file).</summary>
	public Prj2FileRowViewModel? SelectedFile
	{
		get => _selectedFile;
		set
		{
			if (!SetProperty(ref _selectedFile, value))
				return;

			if (!_isLoading && value is not null && !_useLatestFile)
				_ = ChooseFileAsync(value.Name);
		}
	}

	/// <summary>Gets the line under the radio buttons: which file the level opens now.</summary>
	public string OpensText
	{
		get
		{
			if (_level is not { } row)
				return string.Empty;

			string? file = row.Level.StartupFile ?? LevelFiles.FindLatest(row.Level);

			return file is null ? _text["TombIDE.Shell.LevelManager.Details.NoFile"] : _text.Format("TombIDE.Shell.LevelManager.Details.Opens", file);
		}
	}

	/// <summary>Gets or sets a value indicating whether the Resources tab is the one that is shown; the resources are read only then.</summary>
	public bool IsResourcesTab
	{
		get => _isResourcesTab;
		set
		{
			if (!SetProperty(ref _isResourcesTab, value))
				return;

			if (value)
				_ = LoadResourcesAsync();
		}
	}

	/// <summary>Gets a value indicating whether the resources are being read ("Loading resources...").</summary>
	public bool IsLoadingResources
	{
		get => _isLoadingResources;
		private set
		{
			if (SetProperty(ref _isLoadingResources, value))
				OnPropertyChanged(nameof(ShowsResourceTree));
		}
	}

	/// <summary>Gets a value indicating whether the level names any resource file.</summary>
	public bool HasResources
	{
		get => _hasResources;
		private set
		{
			if (SetProperty(ref _hasResources, value))
			{
				OnPropertyChanged(nameof(HasNoResources));
				OnPropertyChanged(nameof(ShowsResourceTree));
			}
		}
	}

	/// <summary>Gets a value indicating whether the resources were read and the level names none.</summary>
	public bool HasNoResources => !_hasResources && !_isLoadingResources && _level is not null;

	/// <summary>Opens a resource: a wad in the Wad Tool, any other file in the program that the shell has for it.</summary>
	public IRelayCommand<LevelResourceViewModel> OpenResourceCommand { get; }

	/// <summary>Shows a resource in the file explorer, its folder with the file selected.</summary>
	public IRelayCommand<LevelResourceViewModel> OpenContainingFolderCommand { get; }

	/// <summary>Asks the shell for the program that opens a resource.</summary>
	public IRelayCommand<LevelResourceViewModel> OpenWithCommand { get; }

	private Project CurrentProject()
		=> _session.Session.Project;

	private void OnSelectionChanged()
	{
		LevelRowViewModel? level = _list.SelectedRow;
		bool sameLevel = level is not null && _level is not null && level.Name == _level.Name && string.Equals(level.Level.Directory, _level.Level.Directory, StringComparison.OrdinalIgnoreCase);

		_level = level;

		LoadFiles();

		OnPropertyChanged(nameof(HasSelection));
		OnPropertyChanged(nameof(HasNoSelection));
		OnPropertyChanged(nameof(HeaderText));
		OnPropertyChanged(nameof(OpensText));
		OnPropertyChanged(nameof(CanChooseFile));
		OnPropertyChanged(nameof(HasNoResources));

		if (_isResourcesTab || !sameLevel)
			_ = LoadResourcesAsync();
	}

	// The grid and the radio buttons follow the level; the properties are set with the loading flag on, so that showing a choice never writes it.
	private void LoadFiles()
	{
		_isLoading = true;

		try
		{
			_files.Clear();

			if (_level is not { } row)
			{
				SetProperty(ref _useLatestFile, true, nameof(UseLatestFile));
				SetProperty(ref _selectedFile, null, nameof(SelectedFile));
				OnPropertyChanged(nameof(UseSpecificFile));

				return;
			}

			ProjectLevel level = row.Level;
			DateTime now = DateTime.Now;
			bool startupIsBackup = level.StartupFile is { } startup && Prj2Files.IsBackup(startup);
			string[] names = row.HasProblem && row.Health == LevelHealth.FolderMissing ? [] : [.. LevelFiles.List(level, includeBackups: _showAllFiles || startupIsBackup)];

			if (startupIsBackup && !_showAllFiles)
			{
				_showAllFiles = true;
				OnPropertyChanged(nameof(ShowAllFiles));
			}

			foreach (string name in names)
				_files.Add(new Prj2FileRowViewModel(name, LevelDateText.Describe(_text, Path.Combine(level.Directory, name), now), Prj2Files.IsBackup(name), _text["TombIDE.Shell.LevelManager.Details.Backup"]));

			bool latest = level.StartupFile is null;

			SetProperty(ref _useLatestFile, latest, nameof(UseLatestFile));
			SetProperty(ref _selectedFile, latest ? null : _files.FirstOrDefault(file => string.Equals(file.Name, level.StartupFile, StringComparison.OrdinalIgnoreCase)), nameof(SelectedFile));

			OnPropertyChanged(nameof(UseSpecificFile));
		}
		finally
		{
			_isLoading = false;
		}
	}

	/// <summary>
	/// Writes the <c>.prj2</c> file that the selected level opens to the project file, and reads the list again. The radio buttons and the grid call it as soon as the choice is made.
	/// </summary>
	/// <param name="fileName">The name of the file, or <see langword="null"/> for the file that was changed last.</param>
	/// <returns>A task that ends when the choice is written and the list shows it.</returns>
	public async Task ChooseFileAsync(string? fileName)
	{
		if (_level is not { } row)
			return;

		if (_session.RefuseWhileBusy(_services.Status, _text))
		{
			// The grid shows what the project holds again.
			LoadFiles();

			return;
		}

		_running++;

		OnPropertyChanged(nameof(CanChooseFile));

		try
		{
			LevelFileChange change = await _services.Levels.SetMainFileAsync(CurrentProject, row.Level, fileName);

			await _list.ReloadFromAsync(change.Project, row.Level);
		}
		catch (Exception exception) when (exception is LevelOperationException or IOException or UnauthorizedAccessException or ProjectFileException)
		{
			s_logger.Warn(exception, "The .prj2 file of the level {0} could not be chosen.", row.Name);

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], new LevelErrorText(_text).Describe(exception));

			// The grid shows what the project holds again.
			LoadFiles();
		}
		finally
		{
			_running--;

			OnPropertyChanged(nameof(CanChooseFile));
			OnPropertyChanged(nameof(OpensText));
		}
	}

	/// <summary>
	/// Reads the programs that the user keeps in the sidebar, for the menu of a resource that is about to be shown.
	/// </summary>
	/// <returns>A task that ends when <see cref="ResourcePrograms"/> has them.</returns>
	public async Task LoadResourceProgramsAsync()
	{
		IdeSettings settings = await _services.Settings.LoadAsync();

		_programs.Clear();

		foreach (string path in settings.SidebarShortcuts ?? [])
		{
			if (string.Equals(Path.GetExtension(path), ".bat", StringComparison.OrdinalIgnoreCase) || s_programsWithoutResources.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
				continue;

			string header = _text.Format("TombIDE.Shell.LevelManager.Resources.OpenWithProgram", SidebarShortcutRules.GetDisplayName(path));

			_programs.Add(new ResourceProgramViewModel(path, header, resource => Start(path, [resource.Path], resource.Path)));
		}
	}

	private async Task LoadResourcesAsync()
	{
		int load = ++_resourceLoads;

		if (_level is not { } row)
		{
			_groups.Clear();

			HasResources = false;
			IsLoadingResources = false;

			return;
		}

		IsLoadingResources = true;

		OnPropertyChanged(nameof(HasNoResources));

		LevelResourceListing listing = await LevelResources.ListAsync(row.Level);

		if (load != _resourceLoads)
			return;

		_groups.Clear();
		_groups.Add(CreateGroup("TombIDE.Shell.LevelManager.Resources.Textures", listing.Textures, LevelResourceKind.Texture, row.Level.Directory));
		_groups.Add(CreateGroup("TombIDE.Shell.LevelManager.Resources.Wads", listing.Wads, LevelResourceKind.Wad, row.Level.Directory));
		_groups.Add(CreateGroup("TombIDE.Shell.LevelManager.Resources.Geometry", listing.ImportedGeometry, LevelResourceKind.Geometry, row.Level.Directory));

		HasResources = !listing.IsEmpty;
		IsLoadingResources = false;

		OnPropertyChanged(nameof(HasNoResources));
	}

	private LevelResourceGroupViewModel CreateGroup(string titleKey, IReadOnlyList<LevelResourceFile> files, LevelResourceKind kind, string levelFolder)
		=> new(_text[titleKey], [.. files.Select(file => new LevelResourceViewModel(file.Path, kind, file.Exists, file.Exists ? GetFolderText(file.Path, levelFolder) : _text["TombIDE.Shell.LevelManager.Resources.NotFound"]))]);

	// The folder that a file comes from, relative to the folder of the level when both are on one drive (the form that the level editor shows: ..\..\Textures).
	private static string GetFolderText(string path, string levelFolder)
	{
		string folder = Path.GetDirectoryName(path) ?? string.Empty;

		return Path.IsPathRooted(folder) && string.Equals(Path.GetPathRoot(folder), Path.GetPathRoot(levelFolder), StringComparison.OrdinalIgnoreCase) ? Path.GetRelativePath(levelFolder, folder) : folder;
	}

	private void OpenResource(LevelResourceViewModel? resource)
	{
		if (resource is not { Exists: true })
			return;

		string? wadTool = resource.Kind == LevelResourceKind.Wad ? _services.Tools.FindProgram("WadTool.exe") : null;

		Start(wadTool ?? resource.Path, wadTool is null ? [] : [resource.Path], resource.Path);
	}

	private void OpenWith(LevelResourceViewModel? resource)
	{
		if (resource is { Exists: true })
			Start("rundll32.exe", ["shell32.dll,OpenAs_RunDLL", resource.Path], resource.Path);
	}

	private void OpenContainingFolder(LevelResourceViewModel? resource)
	{
		if (resource is null)
			return;

		try
		{
			if (resource.Exists)
			{
				_services.Starter.Reveal(resource.Path);
			}
			else if (Path.GetDirectoryName(resource.Path) is { } folder && ProjectRelocation.FindNearestExistingFolder(folder) is { } existing)
			{
				_services.Starter.OpenFolder(existing);
			}
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The folder of {0} could not be shown.", resource.Path);

			_ = _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.LevelManager.Resources.OpenFailed", resource.Name, exception.Message));
		}
	}

	private void Start(string program, IReadOnlyList<string> arguments, string resourcePath)
	{
		try
		{
			_services.Starter.Start(program, arguments);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "{0} could not be started.", resourcePath);

			_ = _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.LevelManager.Resources.OpenFailed", Path.GetFileName(resourcePath), exception.Message));
		}
	}
}
