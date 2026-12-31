using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using System;
using System.Collections.ObjectModel;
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
/// The Import Level page: "Level Manager &gt; Import Level". The file dialog came first (<see cref="LevelListViewModel.ImportCommand"/>), so the page
/// starts with the <c>.prj2</c> file that the user picked. It has the name of the level and of its data file, the three modes (copy that file, copy the selected files of its folder, keep the folder
/// where it is), the shared Script section, and the summary line. While the files copy the form is disabled, Back is disabled, and only Cancel is live; the footer is one progress bar.
/// </summary>
public sealed class ImportLevelPageViewModel : LevelFormViewModelBase
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly string _sourceFile;
	private readonly ObservableCollection<ImportFileRowViewModel> _files = [];

	private LevelImportMode _mode;
	private bool _updateGameSettings = true;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="session">The project that the level is imported into.</param>
	/// <param name="services">What the page needs from the application.</param>
	/// <param name="sourceFile">The <c>.prj2</c> file that the user picked.</param>
	public ImportLevelPageViewModel(ProjectSessionViewModel session, LevelManagerServices services, string sourceFile)
		: base(session, services, "TombIDE.Shell.LevelManager.Import.Title")
	{
		_sourceFile = Path.GetFullPath(sourceFile);

		Files = new ReadOnlyObservableCollection<ImportFileRowViewModel>(_files);

		LoadFiles();

		// One file is imported as it is; a folder with several files offers the choice among them.
		_mode = _files.Count(static file => !file.IsBackup) > 1 ? LevelImportMode.CopySelectedFiles : LevelImportMode.CopySpecifiedFile;

		ImportCommand = new AsyncRelayCommand(ImportAsync, () => CanSubmit);
		SelectAllCommand = new RelayCommand(() => SetAll(true), () => IsIdle);
		DeselectAllCommand = new RelayCommand(() => SetAll(false), () => IsIdle);

		LevelName = Path.GetFileNameWithoutExtension(_sourceFile);
	}

	/// <summary>Gets the path of the <c>.prj2</c> file that the user picked.</summary>
	public string SourceFile => _sourceFile;

	/// <summary>Gets the <c>.prj2</c> files of the folder of the source, for the mode that copies the selected files.</summary>
	public ReadOnlyObservableCollection<ImportFileRowViewModel> Files { get; }

	/// <summary>Gets or sets a value indicating whether only the file that was picked is copied.</summary>
	public bool CopySpecifiedFile
	{
		get => _mode == LevelImportMode.CopySpecifiedFile;
		set => SetMode(LevelImportMode.CopySpecifiedFile, value);
	}

	/// <summary>Gets or sets a value indicating whether the files that are selected in the list are copied.</summary>
	public bool CopySelectedFiles
	{
		get => _mode == LevelImportMode.CopySelectedFiles;
		set => SetMode(LevelImportMode.CopySelectedFiles, value);
	}

	/// <summary>Gets or sets a value indicating whether the folder stays where it is and is listed as an external level.</summary>
	public bool KeepInPlace
	{
		get => _mode == LevelImportMode.KeepInPlace;
		set => SetMode(LevelImportMode.KeepInPlace, value);
	}

	/// <summary>Gets a value indicating whether the list of files is used: the mode copies the selected files.</summary>
	public bool IsFileListEnabled => IsIdle && _mode == LevelImportMode.CopySelectedFiles;

	/// <summary>Gets or sets a value indicating whether the game settings of the <c>.prj2</c> files of the folder are set to those of the project (the mode that keeps the folder in place asks; the copies always do it).</summary>
	public bool UpdateGameSettings
	{
		get => _updateGameSettings;
		set => SetProperty(ref _updateGameSettings, value);
	}

	/// <inheritdoc/>
	public override string SubmitText => Text["TombIDE.Shell.LevelManager.Import.Import"];

	/// <inheritdoc/>
	public override bool CanSubmit => IsIdle && NamesAreValid && (_mode != LevelImportMode.CopySelectedFiles || _files.Any(static file => file.IsSelected));

	/// <summary>Imports the level.</summary>
	public IAsyncRelayCommand ImportCommand { get; }

	/// <summary>Selects every file of the list that can be imported.</summary>
	public IRelayCommand SelectAllCommand { get; }

	/// <summary>Clears the selection of the list.</summary>
	public IRelayCommand DeselectAllCommand { get; }

	/// <inheritdoc/>
	protected override string CheckName(string name)
	{
		string problem = base.CheckName(name);

		if (problem.Length > 0 || _mode == LevelImportMode.KeepInPlace)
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

		if (name.Length == 0)
		{
			SummaryText = string.Empty;

			return;
		}

		Project project = CurrentProject();

		if (_mode == LevelImportMode.KeepInPlace)
		{
			ShowSummary(Text.Format("TombIDE.Shell.LevelManager.Import.Summary.Keep", name, Path.GetDirectoryName(_sourceFile) ?? string.Empty), "General/severity-info");

			return;
		}

		int count = _mode == LevelImportMode.CopySpecifiedFile ? 1 : _files.Count(static file => file.IsSelected);
		string folder = Path.GetRelativePath(project.Root, Path.Combine(project.LevelsDirectory, name)) + Path.DirectorySeparatorChar;

		ShowSummary(Text.Format(count == 1 ? "TombIDE.Shell.LevelManager.Import.Summary.CopyOne" : "TombIDE.Shell.LevelManager.Import.Summary.Copy", count, folder, name), "General/severity-info");
	}

	/// <inheritdoc/>
	protected override void OnValidated()
	{
		ImportCommand.NotifyCanExecuteChanged();
		SelectAllCommand.NotifyCanExecuteChanged();
		DeselectAllCommand.NotifyCanExecuteChanged();
	}

	/// <inheritdoc/>
	protected override void OnBusyChanged()
	{
		OnPropertyChanged(nameof(CanSubmit));
		OnPropertyChanged(nameof(IsFileListEnabled));

		OnValidated();
	}

	private void LoadFiles()
	{
		string folder = Path.GetDirectoryName(_sourceFile) ?? string.Empty;
		DateTime now = DateTime.Now;

		foreach (string file in Prj2Files.ListAll(folder).OrderBy(static file => file, StringComparer.OrdinalIgnoreCase))
		{
			bool isBackup = Prj2Files.IsBackup(file);
			var row = new ImportFileRowViewModel(file, LevelDateText.Describe(Text, file, now), isBackup, Text["TombIDE.Shell.LevelManager.Import.BackupCannot"])
			{
				IsSelected = !isBackup
			};

			row.PropertyChanged += (_, e) =>
			{
				if (e.PropertyName == nameof(ImportFileRowViewModel.IsSelected))
					Revalidate();
			};

			_files.Add(row);
		}
	}

	private void SetMode(LevelImportMode mode, bool isOn)
	{
		if (!isOn || _mode == mode)
			return;

		_mode = mode;

		OnPropertyChanged(nameof(CopySpecifiedFile));
		OnPropertyChanged(nameof(CopySelectedFiles));
		OnPropertyChanged(nameof(KeepInPlace));
		OnPropertyChanged(nameof(IsFileListEnabled));

		Revalidate();
	}

	private void SetAll(bool selected)
	{
		foreach (ImportFileRowViewModel file in _files.Where(static file => !file.IsBackup))
			file.IsSelected = selected;
	}

	private async Task ImportAsync()
	{
		if (!CanSubmit || Session.RefuseWhileBusy(Services.Status, Text))
			return;

		ScriptChoice script = Script.GetChoice();
		string name = LevelNames.ValidateName(LevelName) ?? LevelName.Trim();
		var request = new ImportLevelRequest
		{
			Name = LevelName,
			DataFileName = DataFileName,
			SourcePrj2File = _sourceFile,
			Mode = _mode,
			SelectedFiles = [.. _files.Where(static file => file.IsSelected).Select(static file => file.Path)],
			UpdateGameSettings = _updateGameSettings,
			GenerateScript = script.Generate,
			AmbientSoundId = script.AmbientSoundId,
			EnableHorizon = script.EnableHorizon
		};

		var written = new WrittenFiles(new ImmediateProgress<LevelImportProgress>(ReportProgress));
		CancellationToken token = BeginOperation();

		Services.Status.Report(Text.Format("TombIDE.Shell.LevelManager.Import.Status.Importing", name));

		try
		{
			LevelImportResult result = await Services.Importer.ImportAsync(CurrentProject, request, written, token);

			await RegisterInScriptsAsync(result.Registration, result.Level.Name);
			await ShowInListAsync(result.Level);

			Services.Status.Report(Text.Format("TombIDE.Shell.LevelManager.Import.Status.Imported", result.Level.Name));

			if (result.Failures.Count > 0)
			{
				await Services.Prompts.ShowInformationAsync(
					Text["TombIDE.Shell.Title"],
					Text.Format("TombIDE.Shell.LevelManager.Import.Failures", result.Failures.Count, string.Join(Environment.NewLine, result.Failures.Take(10).Select(static failure => Path.GetFileName(failure.FilePath)))));
			}

			await Prj2RepairNotice.ShowAsync(Services.Prompts, Text["TombIDE.Shell.Title"], result.Repairs);
		}
		catch (OperationCanceledException)
		{
			Services.Status.Report(Text.Format("TombIDE.Shell.LevelManager.Import.Status.Canceled", name));

			if (written.Describe(request.Mode, Text) is { } changed)
				ShowSummary(changed, "General/severity-warning");
			else
				UpdateSummary();
		}
		catch (Exception exception) when (exception is LevelOperationException or IOException or UnauthorizedAccessException or ProjectFileException)
		{
			s_logger.Warn(exception, "Importing the level {0} failed.", name);

			Services.Status.ReportFailure(Text.Format("TombIDE.Shell.LevelManager.Import.Status.Failed", name));

			string problem = Errors.Describe(exception);

			ShowSummary(written.Describe(request.Mode, Text) is { } changed ? problem + " " + changed : problem, string.Empty, isError: true);
		}
		finally
		{
			EndOperation();
		}
	}

	private void ReportProgress(LevelImportProgress progress)
		=> Services.Dispatcher.Post(() =>
		{
			Progress = progress.Total == 0 ? 0.0 : (double)progress.Processed / progress.Total;
			ProgressText = Text.Format("TombIDE.Shell.LevelManager.Import.Progress", progress.Processed, progress.Total);
		});
}

/// <summary>
/// A <c>.prj2</c> file of the folder of the level to import, in the list of the Import Level page: a check box, the name, and when it was changed. A backup of the level editor is listed, disabled
/// and unchecked, with the reason.
/// </summary>
public sealed class ImportFileRowViewModel : ObservableObject
{
	private bool _isSelected;

	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <param name="modifiedText">When the file was changed.</param>
	/// <param name="isBackup">Whether the file is a backup of the level editor.</param>
	/// <param name="backupReason">What the row says for a backup: "Backup, cannot be imported".</param>
	public ImportFileRowViewModel(string path, string modifiedText, bool isBackup, string backupReason)
	{
		Path = path;
		Name = System.IO.Path.GetFileName(path);
		IsBackup = isBackup;
		ModifiedText = isBackup ? backupReason : modifiedText;
	}

	/// <summary>Gets the full path of the file.</summary>
	public string Path { get; }

	/// <summary>Gets the name of the file.</summary>
	public string Name { get; }

	/// <summary>Gets a value indicating whether the file is a backup of the level editor, which cannot be imported.</summary>
	public bool IsBackup { get; }

	/// <summary>Gets a value indicating whether the file can be chosen.</summary>
	public bool CanSelect => !IsBackup;

	/// <summary>Gets the muted text at the end of the row: when the file was changed, or why a backup cannot be imported.</summary>
	public string ModifiedText { get; }

	/// <summary>Gets or sets a value indicating whether the file is copied.</summary>
	public bool IsSelected
	{
		get => _isSelected;
		set => SetProperty(ref _isSelected, value && !IsBackup);
	}
}
