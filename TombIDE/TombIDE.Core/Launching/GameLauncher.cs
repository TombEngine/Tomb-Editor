using System.Collections.Generic;
using System.IO;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Launching;

/// <summary>
/// The launch gate and the start of the game ([SHELL-HOTKEYS]). The engine says what it needs (the compiled script that must exist, the argument for debug mode) as data of its
/// <see cref="Engines.EngineFeatures"/>, so nothing here asks which engine it is.
/// </summary>
public sealed class GameLauncher : IGameLauncher
{
	private readonly IGameProcessProbe _probe;
	private readonly IProgramStarter _starter;

	/// <summary>
	/// Creates the launcher.
	/// </summary>
	/// <param name="probe">Finds the programs of the project that run.</param>
	/// <param name="starter">Starts the launcher of the project.</param>
	public GameLauncher(IGameProcessProbe probe, IProgramStarter starter)
	{
		_probe = probe;
		_starter = starter;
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
	public GameLaunchDecision Launch(Project project)
	{
		GameLaunchDecision decision = Evaluate(project);

		if (decision.Status == GameLaunchStatus.Ready && decision.LauncherPath is { } launcher)
			_starter.Start(launcher, decision.Arguments, Path.GetDirectoryName(launcher));

		return decision;
	}
}
