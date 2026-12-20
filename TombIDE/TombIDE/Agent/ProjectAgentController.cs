using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Composition;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.Agent;

/// <summary>
/// Runs the agent bridge of the shell (<see cref="ProjectAgentRelay.BridgeName"/>) as the settings of the agent bridge say: it starts when the user turns the bridge on in the Options window of
/// a studio and stops when they turn it off, and its list of allowed commands follows the permissions of the projects, the levels, the plugins, the builds and the game as they change.
/// </summary>
/// <remarks>
/// <para>
/// The bridge of the shell lives as long as the window, with or without an open project, so an agent can create and open a project. It reads the user settings that every studio shares
/// (<see cref="StudioContainers.UserSettings"/>): one switch turns both bridges on, and the permissions of the bridge of the studio allow nothing here, because their commands are not in the
/// catalog of the shell.
/// </para>
/// <para>
/// A bridge that does not start (another TombIDE of the same Windows account serves the name) is logged and said in the status bar, not in a box: this happens at every start of a second TombIDE.
/// The bridge is a singleton of the shell, so it stops when the container is disposed at exit.
/// </para>
/// </remarks>
internal sealed class ProjectAgentController(
	AgentBridgeHost bridge,
	StudioContainers studios,
	IAgentApprovalPrompt prompt,
	IShellStatus status,
	ILocalizationService localization,
	ILogger<ProjectAgentController> logger) : IDisposable
{
	/// <summary>The text that tells an agent what the commands of the shell cannot say themselves.</summary>
	public const string Instructions =
		"This is TombIDE, the project manager of Tomb Raider level projects. A command names a project by the full path of its .trproj file or by the name of an open project; with no "
		+ "project named it acts on the project in front of the window. Call projects.list for the open projects and those of the start page, and project.get for the settings of one. "
		+ "Levels are named by their name or the name of their folder (levels.list). Build the levels with levels.build, start the game with game.start, read what it wrote with game.readLog "
		+ "and stop it with game.stop. Files are changed at once and are not undone with Undo. The scripts are edited through the other bridge of TombIDE (TombIDE.exe --mcp-relay), not this one. "
		+ "Only the commands that the user allowed are listed; a command that is not listed does not exist for you.";

	private ISettings? _settings;
	private bool _isStarted;

	/// <summary>
	/// Reads the settings and follows them from now on: the bridge starts when they say so. Call it once, on the UI thread, when the window is on screen.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the reading of the settings.</param>
	/// <returns>A task that completes when the settings were read and applied; it never fails.</returns>
	public async Task StartAsync(CancellationToken cancellationToken = default)
	{
		if (_isStarted)
			return;

		_isStarted = true;

		// The question that asks the user about an agent speaks the language of the IDE.
		if (prompt is AgentApprovalPrompt approval)
			approval.Texts = AgentApprovalWording.Create(localization);

		ISettings settings = studios.UserSettings;

		try
		{
			// Nothing reads the files of the settings before the first studio starts; the bridge stays off when they cannot be read.
			await settings.ReloadAsync(cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			logger.LogWarning(exception, "The settings of the agent bridge of the projects could not be read; it stays off.");

			return;
		}

		if (!_isStarted)
			return;

		_settings = settings;
		settings.SettingChanged += HandleSettingChanged;

		Apply(settings);
	}

	/// <inheritdoc/>
	public void Dispose()
		=> Unsubscribe();

	private void Unsubscribe()
	{
		_isStarted = false;

		if (_settings is { } settings)
			settings.SettingChanged -= HandleSettingChanged;

		_settings = null;
	}

	private void HandleSettingChanged(object? sender, SettingChangedEventArgs e)
	{
		if (_settings is { } settings && e.Id.StartsWith("agent.", StringComparison.Ordinal))
			Apply(settings);
	}

	// The rule first, so a command that was just taken away is out of reach before anything else changes.
	private void Apply(ISettings settings)
	{
		bridge.AllowRule = AgentSettings.CreateRule(settings);

		if (settings.Get(AgentSettings.Enabled))
		{
			if (bridge.IsRunning)
				return;

			AgentBridgeStartResult result = bridge.Start();

			if (result.IsRunning)
			{
				logger.LogInformation("The agent bridge of the projects is on.");

				return;
			}

			logger.LogWarning("The agent bridge of the projects did not start: {Outcome} {Message}", result.Outcome, result.Message);
			status.ReportFailure(Describe(result));
		}
		else if (bridge.IsRunning)
		{
			_ = StopQuietlyAsync();
		}
	}

	private async Task StopQuietlyAsync()
	{
		try
		{
			await bridge.StopAsync().ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			logger.LogWarning(exception, "The agent bridge of the projects did not stop cleanly.");
		}
	}

	private string Describe(AgentBridgeStartResult result)
		=> result.Outcome switch
		{
			AgentBridgeStartOutcome.NameInUse => localization["~TombIDE.Agent.NameInUse"],
			AgentBridgeStartOutcome.NoUiDispatcher or AgentBridgeStartOutcome.NoApprovalPrompt => localization["~TombIDE.Agent.NotReady"],
			_ => localization.Format("~TombIDE.Agent.StartFailed", result.Message ?? result.Outcome.ToString())
		};
}
