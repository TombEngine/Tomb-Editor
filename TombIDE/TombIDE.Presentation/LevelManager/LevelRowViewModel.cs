using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.Toolkit.Localization;
using System.IO;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// A level in the list: its name, the <c>~/file.prj2</c> that it opens (the full path for an external level, which also has the "(Ext.) " prefix), what is wrong with it when it
/// cannot be used, and where its last build is. A level that cannot be used stays in the list and is marked, so that the user decides what to do with it.
/// </summary>
public sealed class LevelRowViewModel : ObservableObject
{
	private readonly Localizer _text;

	private LevelBuildState _buildState;
	private int _buildPercent;

	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="fileText">The muted line under the name.</param>
	/// <param name="health">Whether the level can be used.</param>
	/// <param name="text">The texts.</param>
	public LevelRowViewModel(ProjectLevel level, string fileText, LevelHealth health, Localizer text)
	{
		_text = text;

		Level = level;
		FileText = fileText;
		Health = health;
	}

	/// <summary>Gets the level, as the project lists it.</summary>
	public ProjectLevel Level { get; private set; }

	/// <summary>Gets the name of the level.</summary>
	public string Name => Level.Name;

	/// <summary>Gets the name as the list shows it: an external level has the "(Ext.) " prefix.</summary>
	public string DisplayName => Level.IsExternal ? _text["TombIDE.Shell.LevelManager.ExternalPrefix"] + Level.Name : Level.Name;

	/// <summary>Gets the muted line under the name: <c>~/Root_Cellars.prj2</c>, or the full path of an external level.</summary>
	public string FileText { get; private set; }

	/// <summary>Gets whether the level can be used.</summary>
	public LevelHealth Health { get; private set; }

	/// <summary>Gets a value indicating whether something is wrong with the level (its folder or its files are gone).</summary>
	public bool HasProblem => Health != LevelHealth.Ok;

	/// <summary>Gets what is wrong with the level, as a sentence, or an empty text.</summary>
	public string ProblemText => Health == LevelHealth.Ok ? string.Empty : _text["TombIDE.Shell.LevelManager.Health." + Health];

	/// <summary>Gets where the last build of the level is.</summary>
	public LevelBuildState BuildState
	{
		get => _buildState;
		private set
		{
			if (SetProperty(ref _buildState, value))
			{
				OnPropertyChanged(nameof(BuildText));
				OnPropertyChanged(nameof(IsBuilding));
				OnPropertyChanged(nameof(HasBuildText));
			}
		}
	}

	/// <summary>Gets the text at the end of the row: "Queued", "45 %", "Failed", or an empty text (a tick stands for a success).</summary>
	public string BuildText => _buildState switch
	{
		LevelBuildState.Queued => _text["TombIDE.Shell.LevelManager.Build.Queued"],
		LevelBuildState.Running => _text.Format("TombIDE.Shell.LevelManager.Build.Running", _buildPercent),
		LevelBuildState.Failed => _text["TombIDE.Shell.LevelManager.Build.Failed"],
		_ => string.Empty
	};

	/// <summary>Gets a value indicating whether the end of the row has a text.</summary>
	public bool HasBuildText => BuildText.Length > 0;

	/// <summary>Gets a value indicating whether the level is queued or being built: Re-build Level is disabled for it.</summary>
	public bool IsBuilding => _buildState is LevelBuildState.Queued or LevelBuildState.Running;

	/// <summary>
	/// Shows what the list read about the level now; the build state stays, since a build that runs goes on reporting to this row.
	/// </summary>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="fileText">The muted line under the name.</param>
	/// <param name="health">Whether the level can be used.</param>
	public void Update(ProjectLevel level, string fileText, LevelHealth health)
	{
		Level = level;
		FileText = fileText;
		Health = health;

		OnPropertyChanged(nameof(Level));
		OnPropertyChanged(nameof(Name));
		OnPropertyChanged(nameof(DisplayName));
		OnPropertyChanged(nameof(FileText));
		OnPropertyChanged(nameof(Health));
		OnPropertyChanged(nameof(HasProblem));
		OnPropertyChanged(nameof(ProblemText));
	}

	/// <summary>
	/// Sets where the build of the level is. The build of a level reports through this.
	/// </summary>
	/// <param name="state">The state.</param>
	/// <param name="percent">The part of a running build that is done, from 0 to 100.</param>
	public void SetBuildState(LevelBuildState state, int percent = 0)
	{
		_buildPercent = percent;

		if (_buildState == state)
			OnPropertyChanged(nameof(BuildText));

		BuildState = state;
	}

	/// <summary>
	/// Reads the disk to describe a level: the file that it opens and whether it can be used.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <param name="text">The texts.</param>
	/// <returns>The row.</returns>
	public static LevelRowViewModel Describe(ProjectLevel level, Localizer text)
	{
		LevelHealth health = LevelChecks.Check(level);
		string? file = level.StartupFile ?? (health == LevelHealth.FolderMissing ? null : LevelFiles.FindLatest(level));
		string fileText = file is null ? (level.IsExternal ? level.Directory : string.Empty) : level.IsExternal ? Path.Combine(level.Directory, file) : "~/" + file;

		return new LevelRowViewModel(level, fileText, health, text);
	}
}
