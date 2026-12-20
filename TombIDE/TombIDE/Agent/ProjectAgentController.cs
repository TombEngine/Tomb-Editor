using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;
using System.Windows;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;

namespace TombIDE.Agent;

/// <summary>
/// Runs the agent bridge of the shell (<see cref="AgentTools.TombIdeProjects"/>) as the agent settings of the suite say: its own switch, mode and choices about Auto, which the AI
/// agents page of every studio shows beside those of the studio.
/// </summary>
/// <remarks>
/// <para>
/// The bridge of the shell lives as long as the window, with or without an open project, so an agent can create and open a project. It reads the agent settings through the store that
/// every studio shares (<see cref="ScriptingStudio.Composition.StudioContainers.AgentSettings"/>), because two stores over one file would write each other's changes away.
/// </para>
/// <para>
/// A bridge that does not start (another TombIDE of the same Windows account serves the name) is logged, and the activation of the window tries again once the other one has closed.
/// </para>
/// </remarks>
internal sealed class ProjectAgentController(AgentToolController controller, ILogger<ProjectAgentController> logger)
{
	private bool _isStarted;

	/// <summary>The text that tells an agent what the commands of the shell cannot say themselves.</summary>
	public const string Instructions =
		"This is TombIDE, the project manager of Tomb Raider level projects. A command names a project by the full path of its .trproj file or by the name of an open project; with no "
		+ "project named it acts on the project in front of the window. Call projects.list for the open projects and those of the start page, and project.get for the settings of one. "
		+ "Levels are named by their name or the name of their folder (levels.list). Build the levels with levels.build and the script with project.buildScript, start the game with "
		+ "game.start, read what it wrote with game.readLog and stop it with game.stop. Files are changed at once and are not undone with Undo. The scripts are edited through the other "
		+ "bridge of TombIDE (TombIDE.exe --mcp-relay), not this one. A command that is not listed does not exist for you, and depending on the mode the user chose, an edit may first ask "
		+ "the user, who can refuse it.";

	/// <summary>Gets the controller of the bridge, for the tests.</summary>
	internal AgentToolController Controller => controller;

	/// <summary>
	/// Applies the agent settings and follows them from now on: the bridge starts when they say so. Call it once, on the UI thread, when the window is on screen.
	/// </summary>
	/// <param name="window">The main window: its activation retries a start that found the name in use, and its closing stops the bridge.</param>
	public void Start(Window window)
	{
		if (_isStarted)
			return;

		_isStarted = true;

		try
		{
			// The file is shared with the other tools and windows: their writes reach this one through the watcher.
			controller.Settings.StartWatching();
			controller.Start();

			window.Activated += (_, _) => controller.NotifyActivated();
			window.Closed += (_, _) => _ = StopAsync();
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			logger.LogWarning(exception, "The agent bridge of the projects could not be started.");
		}
	}

	private async Task StopAsync()
	{
		try
		{
			await controller.StopAsync().ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			logger.LogWarning(exception, "The agent bridge of the projects did not stop cleanly.");
		}
	}
}
