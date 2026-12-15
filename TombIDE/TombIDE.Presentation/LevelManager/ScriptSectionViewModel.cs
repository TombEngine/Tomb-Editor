using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Globalization;
using System.IO;
using System.Windows.Input;
using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// The Script section that the New Level and Import Level pages share (plan step 6.3, design V13, V14; [FLOW-NEW-LEVEL], [FLOW-IMPORT-LEVEL]): whether the level is added to the scripts of the
/// engine, the ambient sound, and the horizon. What it offers comes from the engine data (<see cref="LevelScriptSection"/>): "Generate Lua script" for an engine that has a Lua file for each level,
/// a new section of the main script for the classic engines, an entry of the gameflow file for the others; the horizon is offered only by an engine that has it (the reduced state of the design).
/// The page asks for the request to the Scripting Studio with <see cref="CreateRegistration"/>; the studio writes the entries, this view model writes nothing.
/// </summary>
public sealed class ScriptSectionViewModel : ObservableObject
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly Project _project;
	private readonly Localizer _text;
	private readonly IProgramStarter _starter;
	private readonly IShellPrompts _prompts;
	private readonly LevelScriptSection _section;

	private bool _generate = true;
	private bool _enableHorizon = true;
	private string _ambientSoundText;
	private string _dataFileName = string.Empty;

	/// <summary>
	/// Creates the section for a project.
	/// </summary>
	/// <param name="project">The project; its engine decides what the section offers.</param>
	/// <param name="text">The texts.</param>
	/// <param name="starter">Shows the audio folder in the file explorer.</param>
	/// <param name="prompts">Tells the user that the audio folder could not be shown.</param>
	public ScriptSectionViewModel(Project project, Localizer text, IProgramStarter starter, IShellPrompts prompts)
	{
		_project = project;
		_text = text;
		_starter = starter;
		_prompts = prompts;
		_section = LevelScriptSection.For(project.Engine);
		_ambientSoundText = _section.DefaultAmbientSoundId.ToString(CultureInfo.InvariantCulture);

		OpenAudioFolderCommand = new RelayCommand(OpenAudioFolder);
	}

	/// <summary>Raised when something that the summary of the page names changed.</summary>
	public event EventHandler? Changed;

	/// <summary>Gets a value indicating whether the engine has the horizon option (the full section; the reduced one has none).</summary>
	public bool HasHorizon => _section.HasHorizon;

	/// <summary>Gets the text of the check box that turns the script entries on: "Generate Lua script".</summary>
	public string GenerateText => _section.Target switch
	{
		LevelScriptTarget.LuaFile => _text["TombIDE.Shell.LevelManager.Script.GenerateLua"],
		LevelScriptTarget.GameflowFile => _text.Format("TombIDE.Shell.LevelManager.Script.GenerateGameflow", MainScriptName),
		_ => _text.Format("TombIDE.Shell.LevelManager.Script.GenerateClassic", MainScriptName)
	};

	/// <summary>Gets the muted line that says which files the page will create or change.</summary>
	public string DescriptionText => !_generate ? _text["TombIDE.Shell.LevelManager.Script.DescriptionOff"] : _section.Target switch
	{
		LevelScriptTarget.LuaFile => _text.Format("TombIDE.Shell.LevelManager.Script.DescriptionLua", _dataFileName, MainScriptName, LanguageFileName),
		LevelScriptTarget.GameflowFile => _text.Format(HasHorizon ? "TombIDE.Shell.LevelManager.Script.DescriptionGameflowHorizon" : "TombIDE.Shell.LevelManager.Script.DescriptionGameflow", MainScriptName),
		_ => _text.Format("TombIDE.Shell.LevelManager.Script.DescriptionClassic", MainScriptName)
	};

	/// <summary>Gets or sets a value indicating whether the level is added to the scripts of the engine.</summary>
	public bool Generate
	{
		get => _generate;
		set
		{
			if (!SetProperty(ref _generate, value))
				return;

			OnPropertyChanged(nameof(DescriptionText));
			OnPropertyChanged(nameof(OptionsEnabled));

			Changed?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <summary>Gets a value indicating whether the ambient sound and the horizon can be set: the level is added to the scripts.</summary>
	public bool OptionsEnabled => _generate;

	/// <summary>Gets or sets the ambient sound or track of the level, as the user typed it.</summary>
	public string AmbientSoundText
	{
		get => _ambientSoundText;
		set
		{
			if (!SetProperty(ref _ambientSoundText, value))
				return;

			OnPropertyChanged(nameof(IsAmbientSoundValid));
			OnPropertyChanged(nameof(AmbientSoundError));

			Changed?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <summary>Gets a value indicating whether the ambient sound is a whole number that is not negative.</summary>
	public bool IsAmbientSoundValid => !_generate || TryGetAmbientSound(out _);

	/// <summary>Gets what is wrong with the ambient sound, or an empty text.</summary>
	public string AmbientSoundError => IsAmbientSoundValid ? string.Empty : _text["TombIDE.Shell.LevelManager.Script.AmbientInvalid"];

	/// <summary>Gets or sets a value indicating whether the level has a horizon (the skybox is visible); an engine without the option ignores it.</summary>
	public bool EnableHorizon
	{
		get => _enableHorizon;
		set => SetProperty(ref _enableHorizon, value);
	}

	/// <summary>Gets the text of the button that shows the audio folder: "Open /audio/".</summary>
	public string OpenAudioText => _text.Format("TombIDE.Shell.LevelManager.Script.OpenAudio", _section.AudioFolder);

	/// <summary>Shows the audio folder of the engine in the file explorer, so that the user can look up the number of a sound.</summary>
	public ICommand OpenAudioFolderCommand { get; }

	private string MainScriptName => _project.Engine.Script.MainScript.Pattern.TrimStart('*');

	private string LanguageFileName => _project.Engine.Script.LanguageFile.Name ?? MainScriptName;

	/// <summary>
	/// Tells the section the name of the data file of the level, which the Lua file of the level is named after.
	/// </summary>
	/// <param name="dataFileName">The name of the data file, without its extension.</param>
	public void SetDataFileName(string dataFileName)
	{
		if (_dataFileName == dataFileName)
			return;

		_dataFileName = dataFileName;

		OnPropertyChanged(nameof(DescriptionText));
	}

	/// <summary>
	/// Reads the ambient sound.
	/// </summary>
	/// <param name="ambientSoundId">The number.</param>
	/// <returns><see langword="true"/> when the text is a whole number that is not negative.</returns>
	public bool TryGetAmbientSound(out int ambientSoundId)
		=> int.TryParse(_ambientSoundText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out ambientSoundId);

	/// <summary>
	/// Gets what the section asks of the scripts for a level, in the form that Core has (the same for both pages).
	/// </summary>
	/// <returns>The values that the creation and the import take.</returns>
	public ScriptChoice GetChoice()
		=> new(_generate, TryGetAmbientSound(out int sound) ? sound : _section.DefaultAmbientSoundId, _section.HasHorizon && _enableHorizon);

	private void OpenAudioFolder()
	{
		string folder = LevelScriptSection.AudioFolderOf(_project);

		try
		{
			_starter.OpenFolder(Directory.Exists(folder) ? folder : _project.EngineRoot);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The audio folder {0} could not be shown.", folder);

			_ = _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.StartPage.OpenFolderFailed", folder, exception.Message));
		}
	}
}

/// <summary>
/// What the Script section chose for a level.
/// </summary>
/// <param name="Generate">Whether the level is added to the scripts of the engine.</param>
/// <param name="AmbientSoundId">The ambient sound or track.</param>
/// <param name="EnableHorizon">Whether the level has a horizon; <see langword="false"/> for an engine that has no such option.</param>
public sealed record ScriptChoice(bool Generate, int AmbientSoundId, bool EnableHorizon);
