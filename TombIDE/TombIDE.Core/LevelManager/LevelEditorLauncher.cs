using System.IO;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Core.Settings;
using TombLib.Utils;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Opens a level of a project in Tomb Editor: Open Level of the Level Manager, and the command of an agent that does the same.
/// </summary>
/// <remarks>
/// Tomb Editor runs one window unless its settings allow several: a second start hands the file to the running window, which opens it in place of its level and asks the user first about work that is not
/// saved. So a start tells only that the program was started, not that the level is open.
/// </remarks>
/// <param name="tools">Where the programs of the suite are.</param>
/// <param name="starter">Starts the editor.</param>
public sealed class LevelEditorLauncher(SuiteTools tools, IProgramStarter starter)
{
	/// <summary>The file name of the program of Tomb Editor.</summary>
	public const string ProgramName = "TombEditor.exe";

	/// <summary>
	/// Finds what a start needs, without starting anything.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <returns>The file that the level opens and the program, or what keeps the level from being opened.</returns>
	public LevelEditorStart Prepare(ProjectLevel level)
	{
		LevelHealth health = LevelChecks.Check(level);
		string? file = health == LevelHealth.Ok ? LevelFiles.ResolveMain(level) : null;

		// A file that went away between the check and the look for it is a level without a file.
		if (file is null && health == LevelHealth.Ok)
			health = LevelHealth.NoLevelFile;

		return new LevelEditorStart(tools.FindProgram(ProgramName), file, health);
	}

	/// <summary>
	/// Starts Tomb Editor with the file of a level.
	/// </summary>
	/// <param name="start">What <see cref="Prepare"/> found; a start that is not ready starts nothing.</param>
	/// <param name="newWindow">Whether the level opens in a window of its own, also when an editor runs already. Otherwise the settings of the editor decide.</param>
	/// <returns><see langword="true"/> when the program was started.</returns>
	/// <exception cref="ProcessStartException">The program could not be started.</exception>
	public bool Start(LevelEditorStart start, bool newWindow = false)
	{
		if (start is not { Program: { } program, File: { } file })
			return false;

		starter.Start(program, newWindow ? [file, SingleInstanceManagement.NewWindowSwitch] : [file], Path.GetDirectoryName(program));

		return true;
	}
}

/// <summary>
/// What a start of Tomb Editor with a level needs.
/// </summary>
/// <param name="Program">The full path of the program, or <see langword="null"/> when the suite has none.</param>
/// <param name="File">The full path of the <c>.prj2</c> file that the level opens, or <see langword="null"/> when the level cannot be used.</param>
/// <param name="Health">What is wrong with the level, or <see cref="LevelHealth.Ok"/>.</param>
public sealed record LevelEditorStart(string? Program, string? File, LevelHealth Health)
{
	/// <summary>Whether the level can be opened.</summary>
	public bool IsReady => Program is not null && File is not null;
}
