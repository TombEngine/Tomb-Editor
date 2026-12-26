using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core;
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
/// The New Project page: two steps in the start host. Step 1 holds what every project needs, the name, the location and the engine,
/// chosen from a list of the engines with an "About this engine" panel (Markdown from the package manifest), "Install from File..." and, offline, one "Retry". Step 2 is the settings sheet of
/// the engine (<see cref="NewProjectOptionsViewModel"/>). Create runs <see cref="IProjectCreator"/> with progress and Cancel, then opens the new project in a session.
/// </summary>
/// <remarks>
/// <para>
/// Next stays disabled until the name, the location and the engine are valid; the problem of each shows inline under its field. The remote package source lists nothing yet (<c>DeferredRemotePackageSource</c>), so the
/// engines that ship with the IDE and those that the user installed are offered, and an engine that has no package here shows "Not available". An engine that only a working remote
/// source has shows "Unavailable offline" while it cannot be reached, with Retry asking it again.
/// </para>
/// <para>
/// While the project is created the whole sheet is disabled, Back is disabled and only Cancel is live; a canceled or failed creation leaves the sheet as it was.
/// </para>
/// </remarks>
public sealed class NewProjectViewModel : SetupPageViewModelBase
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IEnginePackageCatalog _packages;
	private readonly IProjectCreator _creator;
	private readonly IDialogService _dialogs;
	private readonly IShellPrompts _prompts;
	private readonly IShellStatus _status;
	private readonly IProgramStarter _starter;
	private readonly IUiDispatcher _dispatcher;
	private readonly SetupErrorText _errors;
	private readonly NewProjectOptions _options;
	private readonly ObservableCollection<EngineRowViewModel> _engines = [];

	private string _parentFolder;
	private bool _locationFollowsName = true;
	private string _projectName = string.Empty;
	private string _projectLocation = string.Empty;
	private string _nameError = string.Empty;
	private string _locationError = string.Empty;
	private EngineRowViewModel? _selectedEngine;
	private bool _isOffline;
	private bool _isRefreshing;
	private int _step = 1;
	private NewProjectOptionsViewModel? _sheet;
	private bool _sheetIsValid;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="packages">The engine packages that are offered.</param>
	/// <param name="creator">Creates the project.</param>
	/// <param name="dialogs">Asks for folders and files.</param>
	/// <param name="prompts">Tells the user what could not be done.</param>
	/// <param name="status">Where the page tells what it is doing.</param>
	/// <param name="starter">Opens the address that the music pack downloads from.</param>
	/// <param name="dispatcher">Brings the progress of the creation, which runs on a pool thread, to the UI thread.</param>
	/// <param name="text">The texts.</param>
	/// <param name="shortcuts">The shortcut that the tooltip of Back names.</param>
	/// <param name="options">What the composition of the application gives the page.</param>
	public NewProjectViewModel(
		IEnginePackageCatalog packages,
		IProjectCreator creator,
		IDialogService dialogs,
		IShellPrompts prompts,
		IShellStatus status,
		IProgramStarter starter,
		IUiDispatcher dispatcher,
		Localizer text,
		IShortcutTexts shortcuts,
		NewProjectOptions options)
		: base(text, shortcuts, [text["TombIDE.Shell.NewProject.Title"]])
	{
		_packages = packages;
		_creator = creator;
		_dialogs = dialogs;
		_prompts = prompts;
		_status = status;
		_starter = starter;
		_dispatcher = dispatcher;
		_options = options;
		_errors = new SetupErrorText(text);
		_parentFolder = options.DefaultParentFolder;

		Engines = new ReadOnlyObservableCollection<EngineRowViewModel>(_engines);
		RetryCommand = new AsyncRelayCommand(RefreshAsync, () => IsIdle && !_isRefreshing);
		InstallFromFileCommand = new AsyncRelayCommand(InstallFromFileAsync, () => IsIdle && !_isRefreshing);
		BrowseLocationCommand = new AsyncRelayCommand(BrowseLocationAsync, () => IsIdle);
		NextCommand = new RelayCommand(Next, () => IsIdle && CanGoNext);
		BackCommand = new RelayCommand(() => GoToStep(1), () => IsIdle && _step == 2);
		CreateCommand = new AsyncRelayCommand(CreateAsync, () => IsIdle && CanCreate);
		CancelCommand = new RelayCommand(CancelOrLeave);

		_projectLocation = Combine(_parentFolder, string.Empty);

		UpdateHeading();
		Revalidate();
	}

	/// <summary>Gets the engines that new projects are offered, in the order of the catalog.</summary>
	public ReadOnlyObservableCollection<EngineRowViewModel> Engines { get; }

	/// <summary>Gets the header of the engine list: "Engines (6)".</summary>
	public string EnginesHeader => Text.Format("TombIDE.Shell.NewProject.EnginesHeader", _engines.Count);

	/// <summary>Gets or sets the engine that is selected.</summary>
	public EngineRowViewModel? SelectedEngine
	{
		get => _selectedEngine;
		set
		{
			if (!SetProperty(ref _selectedEngine, value))
				return;

			OnPropertyChanged(nameof(AboutMarkdown));
			OnPropertyChanged(nameof(AboutTitle));

			Revalidate();
		}
	}

	/// <summary>Gets the title of the "About this engine" panel.</summary>
	public string AboutTitle => Text["TombIDE.Shell.NewProject.AboutTitle"];

	/// <summary>Gets the text of the "About this engine" panel in Markdown, for the engine that is selected.</summary>
	public string AboutMarkdown => _selectedEngine?.AboutMarkdown ?? string.Empty;

	/// <summary>Gets a value indicating whether the remote source could not be reached: the list shows "Retry" and the engines that have no package here are faded.</summary>
	public bool IsOffline
	{
		get => _isOffline;
		private set => SetProperty(ref _isOffline, value);
	}

	/// <summary>Gets a value indicating whether the list of engines is being read.</summary>
	public bool IsRefreshing
	{
		get => _isRefreshing;
		private set
		{
			if (!SetProperty(ref _isRefreshing, value))
				return;

			RetryCommand.NotifyCanExecuteChanged();
			InstallFromFileCommand.NotifyCanExecuteChanged();
		}
	}

	/// <summary>Gets or sets the name of the project.</summary>
	public string ProjectName
	{
		get => _projectName;
		set
		{
			if (!SetProperty(ref _projectName, value))
				return;

			if (_locationFollowsName)
				SetLocation(Combine(_parentFolder, value));

			Revalidate();
		}
	}

	/// <summary>Gets or sets the project folder: the folder that is created and filled.</summary>
	public string ProjectLocation
	{
		get => _projectLocation;
		set
		{
			if (!SetProperty(ref _projectLocation, value))
				return;

			// A location that the user typed is the user's: it stops following the name.
			_locationFollowsName = false;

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

	/// <summary>Gets what is wrong with the location, or an empty text.</summary>
	public string LocationError
	{
		get => _locationError;
		private set
		{
			if (SetProperty(ref _locationError, value))
				OnPropertyChanged(nameof(HasLocationError));
		}
	}

	/// <summary>Gets a value indicating whether the location has an error.</summary>
	public bool HasLocationError => _locationError.Length > 0;

	/// <summary>Gets the step that the page is on: 1 or 2.</summary>
	public int Step
	{
		get => _step;
		private set
		{
			if (!SetProperty(ref _step, value))
				return;

			OnPropertyChanged(nameof(IsStep1));
			OnPropertyChanged(nameof(IsStep2));
		}
	}

	/// <summary>Gets a value indicating whether the page shows step 1: name, location, engine.</summary>
	public bool IsStep1 => _step == 1;

	/// <summary>Gets a value indicating whether the page shows step 2: the settings sheet of the engine.</summary>
	public bool IsStep2 => _step == 2;

	/// <summary>Gets the settings sheet of step 2, or <see langword="null"/> before the user went on.</summary>
	public NewProjectOptionsViewModel? Sheet
	{
		get => _sheet;
		private set => SetProperty(ref _sheet, value);
	}

	/// <summary>Gets a value indicating whether step 1 is valid: the name, the location and the engine.</summary>
	public bool CanGoNext => _nameError.Length == 0 && _locationError.Length == 0 && _projectName.Trim().Length > 0 && _selectedEngine is { Offer.CanCreate: true };

	/// <summary>Gets a value indicating whether Create can run: step 1 is valid and so is the sheet.</summary>
	public bool CanCreate => CanGoNext && _step == 2 && _sheet is not null && _sheetIsValid;

	/// <summary>Asks the source of the packages again (the Retry of the list header).</summary>
	public IAsyncRelayCommand RetryCommand { get; }

	/// <summary>Installs an engine package from a file the user downloaded elsewhere.</summary>
	public IAsyncRelayCommand InstallFromFileCommand { get; }

	/// <summary>Asks for the folder that the project is made in.</summary>
	public IAsyncRelayCommand BrowseLocationCommand { get; }

	/// <summary>Goes on to step 2.</summary>
	public IRelayCommand NextCommand { get; }

	/// <summary>Goes back to step 1 (the footer Back of step 2).</summary>
	public IRelayCommand BackCommand { get; }

	/// <summary>Creates the project.</summary>
	public IAsyncRelayCommand CreateCommand { get; }

	/// <summary>Cancels the creation that runs, or leaves the page.</summary>
	public ICommand CancelCommand { get; }

	/// <summary>
	/// Reads the packages that are offered. The page calls it when it opens.
	/// </summary>
	/// <returns>A task that ends when the list is shown.</returns>
	public Task LoadAsync()
		=> RefreshAsync();

	private async Task RefreshAsync()
	{
		IsRefreshing = true;

		try
		{
			EngineOffers offers = await _packages.GetOffersAsync();

			ShowOffers(offers);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PackageException)
		{
			s_logger.Warn(exception, "The engine packages could not be listed.");

			ShowSummary(_errors.Describe(exception), string.Empty, isError: true);
		}
		finally
		{
			IsRefreshing = false;
		}
	}

	private void ShowOffers(EngineOffers offers, EngineDefinition? select = null)
	{
		EngineDefinition? selected = select ?? _selectedEngine?.Offer.Engine;
		EngineRowViewModel[] rows = [.. offers.Offers.Select(CreateRow)];

		_engines.Clear();

		foreach (EngineRowViewModel row in rows)
			_engines.Add(row);

		IsOffline = !offers.IsRemoteReachable;

		// The engine that was selected stays selected; at first the first engine that can be created is.
		SelectedEngine = rows.FirstOrDefault(row => ReferenceEquals(row.Offer.Engine, selected))
			?? rows.FirstOrDefault(static row => row.Offer.CanCreate)
			?? rows.FirstOrDefault();

		OnPropertyChanged(nameof(EnginesHeader));
	}

	private EngineRowViewModel CreateRow(EngineOffer offer)
	{
		string id = offer.Engine.Id;
		string stateText = offer.Availability switch
		{
			EngineAvailability.Bundled => Text["TombIDE.Shell.NewProject.State.Bundled"],
			EngineAvailability.Installed => Text["TombIDE.Shell.NewProject.State.Installed"],
			EngineAvailability.Download => offer.DownloadSize is { } size ? FormatSize(size) : Text["TombIDE.Shell.NewProject.State.Download"],
			EngineAvailability.UnavailableOffline => Text["TombIDE.Shell.NewProject.State.Offline"],
			EngineAvailability.DownloadSeparately => Text["TombIDE.Shell.NewProject.State.DownloadSeparately"],
			_ => Text["TombIDE.Shell.NewProject.State.NotAvailable"]
		};

		// The tagline and the text of the engine ship with the IDE; a package that has its own About text (its manifest) wins over it.
		string tagline = Text.TryGetValue("TombIDE.Shell.NewProject.Engines." + id + ".Tagline", out string? line) ? line : string.Empty;
		string about = offer.Package?.AboutMarkdown is { Length: > 0 } manifest
			? manifest
			: Text.TryGetValue("TombIDE.Shell.NewProject.Engines." + id + ".About", out string? shipped) ? shipped : Text["TombIDE.Shell.NewProject.AboutNone"];

		return new EngineRowViewModel(offer, tagline, stateText, about);
	}

	private async Task InstallFromFileAsync()
	{
		OpenFilePickerOptions options = OpenFilePickerOptions.Default with
		{
			Title = Text["TombIDE.Shell.NewProject.InstallDialog.Title"],
			Filters = [new FilePickerFilter(Text["TombIDE.Shell.NewProject.InstallDialog.Filter"], ["*.zip"])]
		};

		PickerResult picked = await _dialogs.PickOpenFilesAsync(Shell, options);

		if (picked.FirstPath is not { } file)
			return;

		IsRefreshing = true;

		try
		{
			EngineOffer installed = await _packages.InstallFromFileAsync(file);
			EngineOffers offers = await _packages.GetOffersAsync();

			ShowOffers(offers, installed.Engine);

			_status.Report(Text.Format("TombIDE.Shell.NewProject.InstallDialog.Done", installed.Engine.DisplayName));
		}
		catch (PackageException exception)
		{
			s_logger.Warn(exception, "The package {0} could not be installed.", file);

			await _prompts.ShowErrorAsync(Text["TombIDE.Shell.Title"], _errors.Describe(exception));
		}
		finally
		{
			IsRefreshing = false;
		}
	}

	private async Task BrowseLocationAsync()
	{
		string? folder = await PickFolderAsync(_parentFolder, Text["TombIDE.Shell.NewProject.Location.PickerTitle"]);

		if (folder is null)
			return;

		// Browse adds the project name to the folder that was picked; the location follows the name from here on.
		_parentFolder = folder;
		_locationFollowsName = true;

		SetLocation(Combine(_parentFolder, _projectName));
		Revalidate();
	}

	private async Task<string?> PickFolderAsync(string initial, string title)
	{
		string? start = string.IsNullOrWhiteSpace(initial) ? null : ProjectRelocation.FindNearestExistingFolder(initial);
		PickerResult picked = await _dialogs.PickFolderAsync(Shell, FolderPickerOptions.Default with { Title = title, InitialFolderPath = start });

		return picked.FirstPath;
	}

	private async Task<string?> PickMusicPackAsync(string initial)
	{
		OpenFilePickerOptions options = OpenFilePickerOptions.Default with
		{
			Title = Text["TombIDE.Shell.NewProject.Music.PickerTitle"],
			Filters = [new FilePickerFilter(Text["TombIDE.Shell.NewProject.Music.Filter"], ["*.zip"])],
			InitialFolderPath = string.IsNullOrWhiteSpace(initial) ? null : Path.GetDirectoryName(initial)
		};

		PickerResult picked = await _dialogs.PickOpenFilesAsync(Shell, options);

		return picked.FirstPath;
	}

	private void SetLocation(string location)
	{
		_projectLocation = location;

		OnPropertyChanged(nameof(ProjectLocation));
	}

	private static string Combine(string parent, string name)
	{
		string trimmed = name.Trim();

		return trimmed.Length == 0 ? parent : Path.Combine(parent, ProjectFileNames.Sanitize(trimmed));
	}

	private void Next()
	{
		if (_selectedEngine is not { } row)
			return;

		Sheet = new NewProjectOptionsViewModel(row.Offer.Engine, Text, folder => PickFolderAsync(folder, Text["TombIDE.Shell.NewProject.Folder.PickerTitle"]), PickMusicPackAsync, _starter.OpenAddress, Revalidate);

		GoToStep(2);
	}

	private void GoToStep(int step)
	{
		Step = step;

		UpdateHeading();
		Revalidate();
	}

	private void UpdateHeading()
	{
		Heading.Detail = _step == 1
			? Text["TombIDE.Shell.NewProject.Step1"]
			: Text.Format("TombIDE.Shell.NewProject.Step2", _projectName.Trim(), _selectedEngine?.Name ?? string.Empty);
	}

	// Every change of the page ends here: the problem under each field, the summary line, and what the buttons can do.
	private void Revalidate()
	{
		string name = _projectName.Trim();

		NameError = name.Length == 0 || !ProjectNameRules.IsReserved(name) ? string.Empty : Text.Format("TombIDE.Shell.NewProject.Name.Reserved", name);
		LocationError = _projectLocation.Trim().Length == 0 && name.Length == 0 ? string.Empty : SetupFolderRules.CheckNewFolder(_projectLocation, Text) ?? string.Empty;

		// The name is checked for emptiness by the button, not by a message: nobody typed anything wrong yet.
		_sheetIsValid = _sheet?.Validate(_projectLocation.Trim()) ?? false;

		UpdateSummary();
		UpdateHeading();

		OnPropertyChanged(nameof(CanGoNext));
		OnPropertyChanged(nameof(CanCreate));

		NextCommand.NotifyCanExecuteChanged();
		CreateCommand.NotifyCanExecuteChanged();
		BackCommand.NotifyCanExecuteChanged();
	}

	private void UpdateSummary()
	{
		// An engine whose package is downloaded separately says where its package comes from, so the user knows why it cannot be created yet.
		if (_selectedEngine is { Offer.Availability: EngineAvailability.DownloadSeparately } separate)
		{
			ShowSummary(Text.Format("TombIDE.Shell.NewProject.Summary.DownloadSeparately", separate.Name), "General/download");

			return;
		}

		if (_selectedEngine is not { } row || !row.Offer.CanCreate || _projectName.Trim().Length == 0 || _projectLocation.Trim().Length == 0)
		{
			SummaryText = string.Empty;

			return;
		}

		string folder = _projectLocation.Trim();
		bool downloads = row.IsDownload;
		string size = row.Offer.DownloadSize is { } bytes ? FormatSize(bytes) : string.Empty;
		string iconKey = downloads ? "General/download" : "Misc/tick";

		if (_step == 1)
		{
			SummaryText = downloads
				? Text.Format("TombIDE.Shell.NewProject.Summary.WillCreateDownload", folder, row.Name, size)
				: Text.Format("TombIDE.Shell.NewProject.Summary.WillCreate", folder, row.Name);
			SummaryIconKey = iconKey;
			SummaryIsError = false;

			return;
		}

		string head = downloads
			? Text.Format("TombIDE.Shell.NewProject.Summary.DownloadsThenCreates", row.Name, size, folder)
			: Text.Format("TombIDE.Shell.NewProject.Summary.WillCreate", folder, row.Name);

		SummaryText = string.Join(" \u00b7 ", new[] { head }.Concat(_sheet?.DescribeChoices() ?? []));
		SummaryIconKey = iconKey;
		SummaryIsError = false;
	}

	private async Task CreateAsync()
	{
		if (_selectedEngine is not { Offer: { Package: { } package, Source: { } source } offer } || _sheet is null)
			return;

		var request = _sheet.Apply(new NewProjectRequest
		{
			Name = _projectName.Trim(),
			ProjectFolder = Path.GetFullPath(_projectLocation.Trim()),
			Engine = offer.Engine.Id,
			Package = package,
			PackageSource = source
		});

		CancellationToken token = BeginOperation();

		_status.Report(Text.Format("TombIDE.Shell.NewProject.Status.Creating", request.Name));
		UpdateSummary();

		try
		{
			var progress = new ImmediateProgress<ProjectCreationProgress>(ReportProgress);
			ProjectCreationResult result = await _creator.CreateAsync(request, progress, token);

			ShellOpenOutcome outcome = await Shell.OpenProjectAsync(result.Project.FilePath);

			if (outcome.IsOpen)
				_status.Report(Text.Format("TombIDE.Shell.NewProject.Status.Created", result.Project.Name));
		}
		catch (OperationCanceledException)
		{
			s_logger.Info("Creating the project {0} was canceled.", request.Name);

			_status.Report(Text.Format("TombIDE.Shell.NewProject.Status.Canceled", request.Name));
			UpdateSummary();
		}
		catch (Exception exception) when (exception is ProjectSetupException or PackageException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "Creating the project {0} failed.", request.Name);

			_status.ReportFailure(Text.Format("TombIDE.Shell.NewProject.Status.Failed", request.Name));
			ShowSummary(_errors.Describe(exception), string.Empty, isError: true);
		}
		finally
		{
			EndOperation();
		}
	}

	/// <inheritdoc/>
	protected override void OnBusyChanged()
	{
		RetryCommand.NotifyCanExecuteChanged();
		InstallFromFileCommand.NotifyCanExecuteChanged();
		BrowseLocationCommand.NotifyCanExecuteChanged();
		NextCommand.NotifyCanExecuteChanged();
		BackCommand.NotifyCanExecuteChanged();
		CreateCommand.NotifyCanExecuteChanged();
	}

	private void ReportProgress(ProjectCreationProgress progress)
		=> _dispatcher.Post(() =>
		{
			Progress = progress.Fraction;
			ProgressText = Text.Format("TombIDE.Shell.NewProject.Progress." + progress.Step, (int)Math.Round(progress.Fraction * 100.0));
		});
}
