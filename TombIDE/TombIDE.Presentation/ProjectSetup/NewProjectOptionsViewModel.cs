using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Localization;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core;
using TombIDE.Core.Engines;
using TombIDE.Core.ProjectSetup;

namespace TombIDE.Presentation.ProjectSetup;

/// <summary>
/// The settings sheet of step 2 of New Project (design V04): one row for each thing that the engine lets the user decide, and only those. Every row is made from the data of the engine record:
/// the levels location for every engine; the script location where the engine lets the user choose the script folder (and, where it does not, the sentence that says where the scripts are);
/// the plugins location and the FLEP component for an engine that has them; the music pack for an engine that downloads one; the original audio folder for an engine that copies files from it.
/// </summary>
public sealed class NewProjectOptionsViewModel : ObservableObject
{
	private readonly Localizer _text;
	private readonly EngineDefinition _engine;
	private readonly Action _changed;
	private readonly Action<string> _openAddress;

	private bool _includeFlep = true;
	private bool _useMusicPack = true;
	private string _musicPackPath = string.Empty;
	private string _musicStatus = string.Empty;
	private bool _musicStatusIsError;
	private string _originalAudioPath = string.Empty;
	private string _audioStatus = string.Empty;
	private bool _audioStatusIsError;

	/// <summary>
	/// Creates the sheet for an engine.
	/// </summary>
	/// <param name="engine">The engine of the project.</param>
	/// <param name="text">The texts.</param>
	/// <param name="pickFolderAsync">Asks the user for a folder, starting in the folder that it is given; <see langword="null"/> when the user cancels.</param>
	/// <param name="pickMusicPackAsync">Asks the user for the music zip file; <see langword="null"/> when the user cancels.</param>
	/// <param name="openAddress">Opens an address in the browser (the link that downloads the music pack).</param>
	/// <param name="changed">Called when something on the sheet changed, so that the page checks it again.</param>
	public NewProjectOptionsViewModel(
		EngineDefinition engine,
		Localizer text,
		Func<string, Task<string?>> pickFolderAsync,
		Func<string, Task<string?>> pickMusicPackAsync,
		Action<string> openAddress,
		Action changed)
	{
		_engine = engine;
		_text = text;
		_changed = changed;
		_openAddress = openAddress;

		Levels = new FolderChoiceViewModel(
			text["TombIDE.Shell.NewProject.Levels.Title"],
			text["TombIDE.Shell.NewProject.Levels.Description"],
			text["TombIDE.Shell.NewProject.Levels.Default"],
			text["TombIDE.Shell.NewProject.Levels.Custom"],
			pickFolderAsync,
			OnChanged);

		if (engine.Script.AllowsCustomFolder)
		{
			string folderName = engine.Script.DefaultCustomFolder ?? "Script";

			Script = new FolderChoiceViewModel(
				text["TombIDE.Shell.NewProject.Script.Title"],
				text["TombIDE.Shell.NewProject.Script.Description"],
				text.Format("TombIDE.Shell.NewProject.Script.Default", folderName),
				text.Format("TombIDE.Shell.NewProject.Script.Custom", folderName),
				pickFolderAsync,
				OnChanged);
		}
		else
		{
			ScriptFixedText = text.Format("TombIDE.Shell.NewProject.Script.Fixed", "/" + ProjectFolderNames.Engine + "/" + engine.Script.FixedFolder + "/");
		}

		if (engine.Features.SupportsPlugins)
		{
			Plugins = new FolderChoiceViewModel(
				text["TombIDE.Shell.NewProject.Plugins.Title"],
				text["TombIDE.Shell.NewProject.Plugins.Description"],
				text["TombIDE.Shell.NewProject.Plugins.Default"],
				text["TombIDE.Shell.NewProject.Plugins.Custom"],
				pickFolderAsync,
				OnChanged);
		}

		HasFlep = engine.Install.FlepArchive is not null;
		HasMusicPack = engine.MusicPackUrl is not null;
		HasOriginalAudio = engine.OriginalAudioFiles.Count > 0;

		BrowseMusicPackCommand = new AsyncRelayCommand(async () =>
		{
			string? file = await pickMusicPackAsync(_musicPackPath);

			if (file is not null)
				MusicPackPath = file;
		});

		BrowseOriginalAudioCommand = new AsyncRelayCommand(async () =>
		{
			string? folder = await pickFolderAsync(_originalAudioPath);

			if (folder is not null)
				OriginalAudioPath = folder;
		});

		OpenMusicLinkCommand = new RelayCommand(() => _openAddress(engine.MusicPackUrl ?? string.Empty), () => HasMusicPack);
	}

	/// <summary>Gets the levels location row.</summary>
	public FolderChoiceViewModel Levels { get; }

	/// <summary>Gets the script location row, or <see langword="null"/> for an engine whose script folder is fixed.</summary>
	public FolderChoiceViewModel? Script { get; }

	/// <summary>Gets the sentence that says where the fixed script folder is ("Scripts are kept in /Engine/Scripts/ inside the project."), or <see langword="null"/> when the user chooses.</summary>
	public string? ScriptFixedText { get; }

	/// <summary>Gets a value indicating whether the engine has a fixed script folder, so that the row is a statement.</summary>
	public bool HasFixedScript => ScriptFixedText is not null;

	/// <summary>Gets the plugins location row, or <see langword="null"/> for an engine without plugins.</summary>
	public FolderChoiceViewModel? Plugins { get; }

	/// <summary>Gets a value indicating whether the engine has the optional FLEP component.</summary>
	public bool HasFlep { get; }

	/// <summary>Gets or sets a value indicating whether FLEP is added to the project.</summary>
	public bool IncludeFlep
	{
		get => _includeFlep;
		set
		{
			if (SetProperty(ref _includeFlep, value))
				OnChanged();
		}
	}

	/// <summary>Gets a value indicating whether the engine downloads a music pack (the Music row).</summary>
	public bool HasMusicPack { get; }

	/// <summary>Gets or sets a value indicating whether the project gets the music.zip that the user picks; <see langword="false"/> installs it without any music.</summary>
	public bool UseMusicPack
	{
		get => _useMusicPack;
		set
		{
			if (!SetProperty(ref _useMusicPack, value))
				return;

			OnPropertyChanged(nameof(InstallWithoutMusic));
			OnChanged();
		}
	}

	/// <summary>Gets or sets a value indicating whether the project is installed without any music (the other radio button).</summary>
	public bool InstallWithoutMusic
	{
		get => !_useMusicPack;
		set => UseMusicPack = !value;
	}

	/// <summary>Gets or sets the music zip file.</summary>
	public string MusicPackPath
	{
		get => _musicPackPath;
		set
		{
			if (SetProperty(ref _musicPackPath, value))
				OnChanged();
		}
	}

	/// <summary>Gets the line under the music pack box: "Valid .zip file, 61 files", or what is wrong with the file.</summary>
	public string MusicStatus
	{
		get => _musicStatus;
		private set => SetProperty(ref _musicStatus, value);
	}

	/// <summary>Gets a value indicating whether <see cref="MusicStatus"/> is an error.</summary>
	public bool MusicStatusIsError
	{
		get => _musicStatusIsError;
		private set => SetProperty(ref _musicStatusIsError, value);
	}

	/// <summary>Gets a value indicating whether the engine copies files from the audio folder of the original game.</summary>
	public bool HasOriginalAudio { get; }

	/// <summary>Gets or sets the audio folder of the original game; empty skips the step.</summary>
	public string OriginalAudioPath
	{
		get => _originalAudioPath;
		set
		{
			if (SetProperty(ref _originalAudioPath, value))
				OnChanged();
		}
	}

	/// <summary>Gets the line under the original audio box.</summary>
	public string AudioStatus
	{
		get => _audioStatus;
		private set => SetProperty(ref _audioStatus, value);
	}

	/// <summary>Gets a value indicating whether <see cref="AudioStatus"/> is an error.</summary>
	public bool AudioStatusIsError
	{
		get => _audioStatusIsError;
		private set => SetProperty(ref _audioStatusIsError, value);
	}

	/// <summary>Gets the address that the music pack downloads from, or <see langword="null"/>.</summary>
	public string? MusicPackUrl => _engine.MusicPackUrl;

	/// <summary>Gets the names of the files that the engine copies from the original audio folder, for the hint of the row.</summary>
	public string OriginalAudioFileCount => _engine.OriginalAudioFiles.Count.ToString(System.Globalization.CultureInfo.CurrentCulture);

	/// <summary>Asks the user for the music zip file.</summary>
	public ICommand BrowseMusicPackCommand { get; }

	/// <summary>Asks the user for the audio folder of the original game.</summary>
	public ICommand BrowseOriginalAudioCommand { get; }

	/// <summary>Opens the address that the music pack downloads from.</summary>
	public ICommand OpenMusicLinkCommand { get; }

	/// <summary>
	/// Checks the whole sheet and sets the line under each row that is not right.
	/// </summary>
	/// <param name="projectFolder">The folder that the project creates.</param>
	/// <returns><see langword="true"/> when Create can run.</returns>
	public bool Validate(string projectFolder)
	{
		bool valid = true;

		valid &= ValidateFolder(Levels, projectFolder);
		valid &= Script is null || ValidateFolder(Script, projectFolder);
		valid &= Plugins is null || ValidateFolder(Plugins, projectFolder);
		valid &= ValidateMusic();
		valid &= ValidateAudio();

		return valid;
	}

	/// <summary>
	/// Puts what the sheet chose into the request of a new project.
	/// </summary>
	/// <param name="request">The request with the name, the folder, the engine and the package.</param>
	/// <returns>The request with the folders, FLEP, the music pack and the original audio.</returns>
	public NewProjectRequest Apply(NewProjectRequest request)
		=> request with
		{
			LevelsFolder = Levels.Value,
			ScriptFolder = Script?.Value,
			PluginsFolder = Plugins?.Value,
			IncludeFlep = HasFlep && _includeFlep,
			MusicPackArchive = HasMusicPack && _useMusicPack ? _musicPackPath.Trim() : null,
			OriginalAudioFolder = HasOriginalAudio && _originalAudioPath.Trim().Length > 0 ? _originalAudioPath.Trim() : null
		};

	/// <summary>
	/// Describes the folders that the sheet chose for the summary line.
	/// </summary>
	/// <returns>The parts of the line, such as "Levels in D:\Levels" and "with FLEP".</returns>
	public string[] DescribeChoices()
	{
		var parts = new System.Collections.Generic.List<string>();

		if (Levels.Value is { } levels)
			parts.Add(_text.Format("TombIDE.Shell.NewProject.Summary.LevelsIn", levels));

		if (Script?.Value is { } script)
			parts.Add(_text.Format("TombIDE.Shell.NewProject.Summary.ScriptIn", script));

		if (Plugins?.Value is { } plugins)
			parts.Add(_text.Format("TombIDE.Shell.NewProject.Summary.PluginsIn", plugins));

		if (HasFlep && _includeFlep)
			parts.Add(_text["TombIDE.Shell.NewProject.Summary.WithFlep"]);

		if (HasMusicPack)
			parts.Add(_useMusicPack && _musicPackPath.Trim().Length > 0 ? _text.Format("TombIDE.Shell.NewProject.Summary.MusicFrom", Path.GetFileName(_musicPackPath.Trim())) : _text["TombIDE.Shell.NewProject.Summary.NoMusic"]);

		return [.. parts];
	}

	private void OnChanged()
		=> _changed();

	private bool ValidateFolder(FolderChoiceViewModel choice, string projectFolder)
	{
		if (choice.Value is not { } folder)
		{
			choice.Error = string.Empty;

			return true;
		}

		string? problem = SetupFolderRules.CheckNewFolder(folder, _text);

		if (problem is null && IsSameFolder(folder, projectFolder))
			problem = _text["TombIDE.Shell.Setup.FolderIsProject"];

		choice.Error = problem ?? string.Empty;

		return problem is null;
	}

	private static bool IsSameFolder(string left, string right)
	{
		try
		{
			return string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(left)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)), StringComparison.OrdinalIgnoreCase);
		}
		catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
		{
			return false;
		}
	}

	private bool ValidateMusic()
	{
		if (!HasMusicPack)
			return true;

		MusicStatusIsError = false;
		MusicStatus = string.Empty;

		if (!_useMusicPack)
			return true;

		string path = _musicPackPath.Trim();

		if (path.Length == 0)
		{
			// Nothing is chosen yet: Create waits, and the line says what to do (the legacy form required a pack or the choice to go without).
			MusicStatus = _text["TombIDE.Shell.NewProject.Music.Choose"];

			return false;
		}

		try
		{
			using ZipArchive archive = ZipFile.OpenRead(path);

			MusicStatus = _text.Format("TombIDE.Shell.NewProject.Music.Valid", archive.Entries.Count(static entry => entry.Name.Length > 0));

			return true;
		}
		catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
		{
			MusicStatusIsError = true;
			MusicStatus = exception is InvalidDataException ? _text["TombIDE.Shell.NewProject.Music.NotZip"] : _text["TombIDE.Shell.NewProject.Music.Unreadable"];

			return false;
		}
	}

	private bool ValidateAudio()
	{
		if (!HasOriginalAudio)
			return true;

		AudioStatusIsError = false;
		AudioStatus = string.Empty;

		string folder = _originalAudioPath.Trim();

		if (folder.Length == 0)
			return true;

		string? missing = _engine.OriginalAudioFiles.FirstOrDefault(file => !File.Exists(Path.Combine(folder, file)));

		if (missing is not null)
		{
			AudioStatusIsError = true;
			AudioStatus = _text.Format("TombIDE.Shell.NewProject.Audio.Missing", missing);

			return false;
		}

		AudioStatus = _text.Format("TombIDE.Shell.NewProject.Audio.Found", _engine.OriginalAudioFiles.Count);

		return true;
	}
}
