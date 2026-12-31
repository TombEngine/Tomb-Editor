using System;
using System.Collections.Generic;
using System.IO;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Launching;

/// <summary>
/// The launch gate and the start of the game. The engine says what it needs (the compiled script that must exist, the argument for debug mode) as data of its
/// <see cref="Engines.EngineFeatures"/>, so nothing here asks which engine it is.
/// </summary>
public sealed class GameLauncher : IGameLauncher
{
	private readonly IGameProcessProbe _probe;
	private readonly IProgramStarter _starter;
	private readonly ILauncherFiles _files;
	private readonly GameRuns? _runs;

	/// <summary>
	/// Creates the launcher.
	/// </summary>
	/// <param name="probe">Finds the programs of the project that run.</param>
	/// <param name="starter">Starts the launcher of the project.</param>
	public GameLauncher(IGameProcessProbe probe, IProgramStarter starter)
		: this(probe, starter, new WindowsLauncherFiles())
	{ }

	/// <summary>
	/// Creates the launcher.
	/// </summary>
	/// <param name="probe">Finds the programs of the project that run.</param>
	/// <param name="starter">Starts the launcher of the project.</param>
	/// <param name="files">Tells whether the launcher of a project is TombIDE's own, for the preview of the splash screen.</param>
	/// <param name="runs">Remembers the games that were started, or <see langword="null"/> when nobody asks for them.</param>
	public GameLauncher(IGameProcessProbe probe, IProgramStarter starter, ILauncherFiles files, GameRuns? runs = null)
	{
		_probe = probe;
		_starter = starter;
		_files = files;
		_runs = runs;
	}

	/// <inheritdoc/>
	public GameLaunchDecision Evaluate(Project project)
	{
		string? launcher = project.FindLauncher();
		string[] arguments = project.Engine.Features.DebugLaunchArgument is { } debug ? [debug] : [];

		if (launcher is null)
			return new GameLaunchDecision(GameLaunchStatus.NoLauncher, null, arguments, null, []);

		if (project.Engine.Features.CompiledScriptFile is { } compiled && !File.Exists(Path.Combine(project.EngineRoot, compiled)))
			return new GameLaunchDecision(GameLaunchStatus.NeedsCompiledScript, launcher, arguments, compiled, []);

		IReadOnlyList<string> running = _probe.FindRunning(project.Root);

		return running.Count > 0
			? new GameLaunchDecision(GameLaunchStatus.AlreadyRunning, launcher, arguments, null, running)
			: new GameLaunchDecision(GameLaunchStatus.Ready, launcher, arguments, null, []);
	}

	/// <inheritdoc/>
	public SplashPreviewDecision EvaluateSplashPreview(Project project)
	{
		if (project.FindProjectLauncher() is not { } launcher)
			return new SplashPreviewDecision(SplashPreviewStatus.NoLauncher, null);

		// Only the launcher that TombIDE makes shows the splash screen; a program of the user in its place does not know the argument.
		return string.Equals(_files.GetOriginalFileName(launcher), "launch.exe", StringComparison.OrdinalIgnoreCase)
			? new SplashPreviewDecision(SplashPreviewStatus.Ready, launcher)
			: new SplashPreviewDecision(SplashPreviewStatus.NotTombIdeLauncher, launcher);
	}

	/// <inheritdoc/>
	public SplashPreviewDecision StartSplashPreview(Project project)
	{
		SplashPreviewDecision decision = EvaluateSplashPreview(project);

		if (decision.Status == SplashPreviewStatus.Ready && decision.LauncherPath is { } launcher)
			_starter.Start(launcher, ["-p"], Path.GetDirectoryName(launcher));

		return decision;
	}

	/// <inheritdoc/>
	public GameLaunchDecision Launch(Project project)
	{
		GameLaunchDecision decision = Evaluate(project);

		if (decision.Status != GameLaunchStatus.Ready || decision.LauncherPath is not { } launcher)
			return decision;

		if (_starter.StartAndHold(launcher, decision.Arguments, Path.GetDirectoryName(launcher)) is not { } program)
			return decision;

		if (_runs is null)
			program.Dispose();
		else
			_runs.Add(project, program);

		return decision;
	}
}
