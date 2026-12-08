using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using NLog;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Processes;
using TombIDE.Core.Publish;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Headings;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.Publish;

/// <summary>
/// The Publish page of the Level Manager (plan step 6.7, design V18; covers [FLOW-ARCHIVE]): "Level Manager &gt; Publish", with the text of the <c>README.txt</c> on the left (edited in the text
/// editor of the Scripting Studio, which the view makes), and on the right the archive file with Browse and what the archive will contain. Generate Archive writes the archive with a progress bar and
/// Cancel in the footer; when it is done the footer says "Archive created" with Show in Explorer and Generate Again.
/// </summary>
public sealed class PublishPageViewModel : OperationPageViewModelBase
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectSessionViewModel _session;
	private readonly LevelManagerServices _services;
	private readonly ObservableCollection<PublishPlanLine> _lines = [];

	private PublishPlan? _plan;
	private PublishPageState _state = PublishPageState.Ready;
	private string _readmeText = string.Empty;
	private string _archivePath;
	private string _archiveError = string.Empty;
	private string _estimatedSize = string.Empty;
	private string _doneText = string.Empty;
	private string _createdPath = string.Empty;
	private bool _isPlanLoaded;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="session">The project that is published.</param>
	/// <param name="services">What the pages of the Level Manager need from the application.</param>
	public PublishPageViewModel(ProjectSessionViewModel session, LevelManagerServices services)
		: base(
			services.Text,
			_ => new SubPageHeadingViewModel(session, services.Text, services.Shortcuts, [services.Text["TombIDE.Shell.Modes.Levels.Title"], services.Text["TombIDE.Shell.Publish.Title"]]))
	{
		_session = session;
		_services = services;
		_archivePath = Path.Combine(session.Session.Project.Root, services.Publisher.SuggestFileName(session.Session.Project));

		Title = services.Text["TombIDE.Shell.Publish.Title"];
		Lines = new ReadOnlyObservableCollection<PublishPlanLine>(_lines);

		BrowseCommand = new AsyncRelayCommand(BrowseAsync, () => IsIdle && _state == PublishPageState.Ready);
		GenerateCommand = new AsyncRelayCommand(GenerateAsync, () => CanGenerate);
		CancelCommand = new RelayCommand(CancelOrLeave);
		ShowInExplorerCommand = new RelayCommand(ShowInExplorer, () => _createdPath.Length > 0);
		GenerateAgainCommand = new RelayCommand(GenerateAgain, () => IsIdle);

		Loaded = LoadPlanAsync();
		Validate();
	}

	/// <summary>Gets the project that is published.</summary>
	public ProjectSessionViewModel Session => _session;

	/// <summary>Gets a task that ends when the list of what the archive contains was made.</summary>
	public Task Loaded { get; }

	/// <summary>Gets what the footer shows.</summary>
	public PublishPageState State
	{
		get => _state;
		private set
		{
			if (!SetProperty(ref _state, value))
				return;

			OnPropertyChanged(nameof(IsReady));
			OnPropertyChanged(nameof(IsDone));
			OnPropertyChanged(nameof(IsFormEnabled));

			NotifyCommands();
		}
	}

	/// <summary>Gets a value indicating whether the page waits for Generate Archive.</summary>
	public bool IsReady => _state == PublishPageState.Ready;

	/// <summary>Gets a value indicating whether an archive was made and the footer says so.</summary>
	public bool IsDone => _state == PublishPageState.Done;

	/// <summary>Gets a value indicating whether the form can be edited: not while the archive is written (design M02).</summary>
	public bool IsFormEnabled => IsIdle;

	/// <summary>Gets or sets the text of the <c>README.txt</c> at the root of the archive; an empty text gives an archive without one.</summary>
	public string ReadmeText
	{
		get => _readmeText;
		set
		{
			if (!SetProperty(ref _readmeText, value))
				return;

			RefreshLines();
		}
	}

	/// <summary>Gets or sets the path of the archive file.</summary>
	public string ArchivePath
	{
		get => _archivePath;
		set
		{
			if (!SetProperty(ref _archivePath, value))
				return;

			Validate();
		}
	}

	/// <summary>Gets what is wrong with the path of the archive, or an empty text.</summary>
	public string ArchiveError
	{
		get => _archiveError;
		private set
		{
			if (SetProperty(ref _archiveError, value))
				OnPropertyChanged(nameof(HasArchiveError));
		}
	}

	/// <summary>Gets a value indicating whether the path of the archive has an error.</summary>
	public bool HasArchiveError => _archiveError.Length > 0;

	/// <summary>Gets what the archive will contain: one line for the engine and the launcher, one for the compiled levels, one for the README.</summary>
	public ReadOnlyObservableCollection<PublishPlanLine> Lines { get; }

	/// <summary>Gets the estimated size of the archive, before it is compressed ("96 MB").</summary>
	public string EstimatedSize
	{
		get => _estimatedSize;
		private set => SetProperty(ref _estimatedSize, value);
	}

	/// <summary>Gets the footer line of a finished archive: "Archive created: Verdant_Temple.zip (96 MB)".</summary>
	public string DoneText
	{
		get => _doneText;
		private set => SetProperty(ref _doneText, value);
	}

	/// <summary>Gets the path of the archive that was made, or an empty text.</summary>
	public string CreatedPath => _createdPath;

	/// <summary>Gets a value indicating whether Generate Archive can run: the list was made, the project has files to ship and the path is valid.</summary>
	public bool CanGenerate => IsIdle && _state == PublishPageState.Ready && _isPlanLoaded && _plan is { FileCount: > 0 } && ArchiveError.Length == 0 && _archivePath.Trim().Length > 0;

	/// <summary>Asks for the archive file and puts its path into the box.</summary>
	public IAsyncRelayCommand BrowseCommand { get; }

	/// <summary>Writes the archive.</summary>
	public IAsyncRelayCommand GenerateCommand { get; }

	/// <summary>Cancels the archive that is written, or leaves the page.</summary>
	public ICommand CancelCommand { get; }

	/// <summary>Shows the archive in the file explorer.</summary>
	public ICommand ShowInExplorerCommand { get; }

	/// <summary>Brings the page back to the form, to make another archive.</summary>
	public ICommand GenerateAgainCommand { get; }

	/// <inheritdoc/>
	protected override void Leave()
		=> _ = _session.GoBack();

	/// <inheritdoc/>
	protected override void OnBusyChanged()
	{
		OnPropertyChanged(nameof(IsFormEnabled));

		NotifyCommands();
	}

	private async Task LoadPlanAsync()
	{
		try
		{
			_plan = await _services.Publisher.PlanAsync(() => _session.Session.Project);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PublishException)
		{
			s_logger.Warn(exception, "The files of the archive of {0} could not be listed.", _session.Name);

			ShowSummary(_services.Text.Format("TombIDE.Shell.Publish.Error.List", exception.Message), "General/severity-error", isError: true);
		}

		_isPlanLoaded = true;

		RefreshLines();

		if (_plan is { FileCount: 0 })
			ShowSummary(_services.Text["TombIDE.Shell.Publish.Error.NothingToPublish"], "General/severity-error", isError: true);

		NotifyCommands();
	}

	private void RefreshLines()
	{
		_lines.Clear();

		if (_plan is not { } plan)
			return;

		string dataExtension = _session.Session.Project.Engine.DataFileExtension;
		int levels = plan.Entries.Count(entry => entry.ArchivePath.EndsWith(dataExtension, StringComparison.OrdinalIgnoreCase));
		int engine = plan.FileCount;
		long readmeBytes = _readmeText.Trim().Length == 0 ? 0 : System.Text.Encoding.UTF8.GetByteCount(_readmeText);

		_lines.Add(new PublishPlanLine(_services.Text["TombIDE.Shell.Publish.Plan.Engine"], _services.Text.Format("TombIDE.Shell.Publish.Plan.Files", engine)));
		_lines.Add(new PublishPlanLine(_services.Text.Format("TombIDE.Shell.Publish.Plan.Levels", dataExtension), _services.Text.Format("TombIDE.Shell.Publish.Plan.Files", levels)));
		_lines.Add(new PublishPlanLine(_services.Text["TombIDE.Shell.Publish.Plan.Readme"], _services.Text[readmeBytes > 0 ? "TombIDE.Shell.Publish.Plan.ReadmeFromText" : "TombIDE.Shell.Publish.Plan.ReadmeNone"]));

		EstimatedSize = FormatSize(plan.TotalSize + readmeBytes);
	}

	private void Validate()
	{
		string path = _archivePath.Trim();

		ArchiveError = ValidatePath(path);

		NotifyCommands();
	}

	private string ValidatePath(string path)
	{
		if (path.Length == 0)
			return _services.Text["TombIDE.Shell.Publish.Error.PathEmpty"];

		try
		{
			string full = Path.GetFullPath(path);
			string folder = Path.GetDirectoryName(full) ?? string.Empty;

			string fileName = Path.GetFileName(full);

			if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
				return _services.Text["TombIDE.Shell.Publish.Error.PathInvalid"];

			if (fileName.Length == 0 || !string.Equals(Path.GetExtension(full), ".zip", StringComparison.OrdinalIgnoreCase))
				return _services.Text["TombIDE.Shell.Publish.Error.NotZip"];

			return Directory.Exists(folder) ? string.Empty : _services.Text.Format("TombIDE.Shell.Publish.Error.FolderMissing", folder);
		}
		catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
		{
			return _services.Text["TombIDE.Shell.Publish.Error.PathInvalid"];
		}
	}

	private async Task BrowseAsync()
	{
		string current = _archivePath.Trim();
		string? initialFolder = null;

		try
		{
			initialFolder = current.Length == 0 ? _session.Session.Project.Root : Path.GetDirectoryName(Path.GetFullPath(current));
		}
		catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
		{
			initialFolder = _session.Session.Project.Root;
		}

		SaveFilePickerOptions options = SaveFilePickerOptions.Default with
		{
			Title = _services.Text["TombIDE.Shell.Publish.PickerTitle"],
			InitialFolderPath = initialFolder,
			InitialFileName = current.Length == 0 ? _services.Publisher.SuggestFileName(_session.Session.Project) : Path.GetFileName(current),
			DefaultExtension = ".zip",

			// The page asks about an archive that is there when Generate Archive is pressed, whether the path was picked or typed.
			OverwritePrompt = false,
			Filters = [new FilePickerFilter(_services.Text["TombIDE.Shell.Publish.PickerFilter"], ["*.zip"])]
		};

		PickerResult picked = await _services.Dialogs.PickSaveFileAsync(_session.DialogOwner, options);

		if (picked.FirstPath is { } file)
			ArchivePath = file;
	}

	private async Task GenerateAsync()
	{
		string output = Path.GetFullPath(_archivePath.Trim());

		// The archive that is there is replaced only when the new one is whole, but the user is asked first, as the Save dialog of the legacy page did.
		if (File.Exists(output) && !await _services.Prompts.ConfirmAsync(
			_services.Text["TombIDE.Shell.Publish.Replace.Title"],
			_services.Text.Format("TombIDE.Shell.Publish.Replace.Message", Path.GetFileName(output)),
			_services.Text["TombIDE.Shell.Publish.Replace.Confirm"],
			_services.Text["TombIDE.Shell.Publish.Replace.Cancel"]))
		{
			return;
		}

		CancellationToken token = BeginOperation();

		SummaryText = string.Empty;
		ProgressText = _services.Text["TombIDE.Shell.Publish.Progress.Start"];

		_services.Status.Report(_services.Text.Format("TombIDE.Shell.Publish.Status.Writing", Path.GetFileName(output)));
		_services.Status.ReportProgress(0.0, null);

		try
		{
			PublishResult result = await _services.Publisher.PublishAsync(
				() => _session.Session.Project,
				new PublishRequest(output, _readmeText),
				new DispatchedProgress<PublishProgress>(_services.Dispatcher, ReportProgress),
				token);

			_createdPath = result.ArchivePath;
			DoneText = _services.Text.Format("TombIDE.Shell.Publish.Done.Text", Path.GetFileName(result.ArchivePath), FormatSize(result.ArchiveSize));

			OnPropertyChanged(nameof(CreatedPath));

			_services.Status.Report(_services.Text.Format("TombIDE.Shell.Publish.Status.Created", Path.GetFileName(result.ArchivePath)));

			State = PublishPageState.Done;
		}
		catch (OperationCanceledException)
		{
			_services.Status.Report(_services.Text["TombIDE.Shell.Publish.Status.Canceled"]);

			ShowSummary(_services.Text["TombIDE.Shell.Publish.Status.Canceled"], "Misc/tick");
		}
		catch (PublishException exception)
		{
			s_logger.Warn(exception, "The archive {0} could not be made.", output);

			_services.Status.ReportFailure(_services.Text["TombIDE.Shell.Publish.Status.Failed"]);

			ShowSummary(Describe(exception), "General/severity-error", isError: true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The archive {0} could not be made.", output);

			_services.Status.ReportFailure(_services.Text["TombIDE.Shell.Publish.Status.Failed"]);

			ShowSummary(_services.Text.Format("TombIDE.Shell.Publish.Error.Write", Path.GetFileName(output), exception.Message), "General/severity-error", isError: true);
		}
		finally
		{
			_services.Status.ReportProgress(null, null);

			EndOperation();

			NotifyCommands();
		}
	}

	private void ReportProgress(PublishProgress progress)
	{
		Progress = progress.Fraction;
		ProgressText = progress.CurrentFile is { } file
			? _services.Text.Format("TombIDE.Shell.Publish.Progress.File", (int)Math.Round(progress.Fraction * 100.0), file.Replace('/', '\\'))
			: _services.Text["TombIDE.Shell.Publish.Progress.Start"];

		_services.Status.ReportProgress(progress.Fraction, null);
	}

	private string Describe(PublishException exception) => exception.Problem switch
	{
		PublishProblem.NothingToPublish => _services.Text["TombIDE.Shell.Publish.Error.NothingToPublish"],
		PublishProblem.OutputFolderMissing => _services.Text.Format("TombIDE.Shell.Publish.Error.FolderMissing", exception.Detail ?? string.Empty),
		_ => _services.Text.Format("TombIDE.Shell.Publish.Error.Write", Path.GetFileName(exception.Detail ?? string.Empty), exception.InnerException?.Message ?? exception.Message)
	};

	private void ShowInExplorer()
	{
		try
		{
			_services.Starter.Reveal(_createdPath);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The archive {0} could not be shown.", _createdPath);

			_ = _services.Prompts.ShowErrorAsync(_services.Text["TombIDE.Shell.Title"], exception.Message);
		}
	}

	private void GenerateAgain()
	{
		SummaryText = string.Empty;

		State = PublishPageState.Ready;

		// The project can have changed since the list was made (a level was built): the list is made again, and the old one stays until then.
		_ = ReloadPlanAsync();
	}

	private async Task ReloadPlanAsync()
	{
		await LoadPlanAsync();

		Validate();
	}

	private static string FormatSize(long bytes)
	{
		const double kilo = 1024.0;

		return bytes switch
		{
			>= 1073741824L => (bytes / (kilo * kilo * kilo)).ToString("0.#", System.Globalization.CultureInfo.CurrentCulture) + " GB",
			>= 1048576L => Math.Max(1, (int)Math.Round(bytes / (kilo * kilo))) + " MB",
			>= 1024L => Math.Max(1, (int)Math.Round(bytes / kilo)) + " KB",
			_ => bytes + " B"
		};
	}

	private void NotifyCommands()
	{
		BrowseCommand.NotifyCanExecuteChanged();
		GenerateCommand.NotifyCanExecuteChanged();
		(ShowInExplorerCommand as RelayCommand)?.NotifyCanExecuteChanged();
		(GenerateAgainCommand as RelayCommand)?.NotifyCanExecuteChanged();

		OnPropertyChanged(nameof(CanGenerate));
	}
}

/// <summary>
/// What the Publish page shows.
/// </summary>
public enum PublishPageState
{
	/// <summary>The page waits for Generate Archive.</summary>
	Ready,

	/// <summary>An archive was made.</summary>
	Done
}

/// <summary>
/// A line of "The archive will contain": what, and how many files or what it is made of.
/// </summary>
/// <param name="Label">What the line is about.</param>
/// <param name="Value">How many files, or where it comes from.</param>
public sealed record PublishPlanLine(string Label, string Value);
