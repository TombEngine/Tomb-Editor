using System.Collections.Generic;

namespace TombIDE.Core.Launching;

/// <summary>
/// Whether the game of a project can be started now, and if it can, how.
/// </summary>
public enum GameLaunchStatus
{
	/// <summary>The game can be started.</summary>
	Ready,

	/// <summary>The project has neither a launcher nor an engine executable.</summary>
	NoLauncher,

	/// <summary>The engine reads a compiled script and there is none yet: the user compiles the first script before the game can start ([SHELL-HOTKEYS]).</summary>
	NeedsCompiledScript,

	/// <summary>A program of the project is running already; a second one is not started.</summary>
	AlreadyRunning
}

/// <summary>
/// The answer of the launch gate for one project.
/// </summary>
/// <param name="Status">Whether the game can start.</param>
/// <param name="LauncherPath">The program that starts the game, or <see langword="null"/> when the project has none.</param>
/// <param name="Arguments">The arguments of the program: the debug argument of the engine, when it has one.</param>
/// <param name="MissingFile">The compiled script that is missing (<see cref="GameLaunchStatus.NeedsCompiledScript"/>), relative to the engine folder; otherwise <see langword="null"/>.</param>
/// <param name="RunningPrograms">The programs of the project that run now (<see cref="GameLaunchStatus.AlreadyRunning"/>); otherwise empty.</param>
public sealed record GameLaunchDecision(
	GameLaunchStatus Status,
	string? LauncherPath,
	IReadOnlyList<string> Arguments,
	string? MissingFile,
	IReadOnlyList<string> RunningPrograms);

/// <summary>
/// Whether the splash screen of the launcher of a project can be previewed now (plan step 8.2c).
/// </summary>
public enum SplashPreviewStatus
{
	/// <summary>The launcher can be started to show the splash screen.</summary>
	Ready,

	/// <summary>The project has no launcher (the legacy project structure).</summary>
	NoLauncher,

	/// <summary>The project has a program of the user in place of the launcher of TombIDE: only the launcher of TombIDE shows the splash screen of a project (its original file name is <c>launch.exe</c>).</summary>
	NotTombIdeLauncher
}

/// <summary>
/// The answer to the question whether the splash screen can be previewed.
/// </summary>
/// <param name="Status">Whether the preview can start.</param>
/// <param name="LauncherPath">The launcher, or <see langword="null"/> when the project has none.</param>
public sealed record SplashPreviewDecision(SplashPreviewStatus Status, string? LauncherPath);
