using Nickelony.Toolkit.Commands;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The agent bridge in the life of a studio: it starts the controller that runs the bridge as the agent settings of the suite say, and gives the user the switch of TombIDE and the
/// one Copy Agent Setup of the suite as commands.
/// </summary>
/// <remarks>
/// <para>
/// A project-scoped step, because the commands are; it runs once the agent commands have registered, so the commands an agent can reach are complete. The bridge host is one per
/// container and serves a pipe of its own, which the list of the running instances names with the folder of the project, so an agent picks the project it works on. The bridge never
/// starts by itself: the switch is off by default and lives in a file of the Windows account, so a project cannot turn it on.
/// </para>
/// <para>
/// When the main window of TombIDE comes to the front, the controller reads the file again and retries a start that failed (<see cref="AgentToolController.NotifyActivated"/>), as the
/// other tools do.
/// </para>
/// <para>
/// The status of the agents of the studio shows in the status bar of the window of TombIDE, beside the one of the projects (<see cref="AgentStatusList"/>), from the start of the studio to its end.
/// </para>
/// </remarks>
internal sealed class AgentBridgeController(
	AgentToolController controller,
	AgentStatusViewModel status,
	AgentStatusList statuses,
	AgentBridgeUserRequest request,
	CommandHost host,
	IStudioClipboard clipboard,
	IMessageBoxService messages,
	ILocalizationService localization,
	IScriptingStudioProjectSource project,
	ProjectScope scope) : IStudioStartupStep, IStudioStopStep, IDisposable
{
	private IDisposable? _registration;
	private bool _isStarted;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Modules;

	/// <summary>Gets the controller of the bridge, for the Options window and the tests.</summary>
	internal AgentToolController Controller => controller;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.agentBridge", [CreateToggleCommand(), CreateCopySetupCommand()]);

		controller.Bridge.Document = project.ProjectRoot;
		controller.Settings.Changed += HandleSettingsChanged;
		controller.Settings.StartWatching();
		controller.Start();
		statuses.Add(status, () => localization.Format("~TombIDE.Agent.StatusScripts", project.DisplayName));
		scope.MainWindowFocusChanged += HandleMainWindowFocusChanged;
		_isStarted = true;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public async Task StopAsync(CancellationToken cancellationToken)
	{
		controller.Settings.Changed -= HandleSettingsChanged;
		scope.MainWindowFocusChanged -= HandleMainWindowFocusChanged;
		_isStarted = false;

		await controller.StopAsync().ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		controller.Settings.Changed -= HandleSettingsChanged;
		scope.MainWindowFocusChanged -= HandleMainWindowFocusChanged;
		statuses.Remove(status);
		controller.Dispose();
		_registration?.Dispose();
	}

	// The check mark of the switch follows the file, which the Options window, another window or another tool of the suite may write.
	private void HandleSettingsChanged(object? sender, EventArgs e)
	{
		if (_isStarted)
			host.RaiseCommandStateChanged(AgentCommandIds.Toggle);
	}

	// A start that failed, or a switch that went on while the file was locked, is tried again when the window comes to the front.
	private void HandleMainWindowFocusChanged(object? sender, bool isFocused)
	{
		if (_isStarted && isFocused)
			controller.NotifyActivated();
	}

	private CommandDescriptor CreateToggleCommand()
		=> CommandDescriptor
			.CreateWithoutResult(AgentCommandIds.Toggle, CommandKind.Action, ToggleAsync)
			.WithTitle(localization["~TombIDE.Agent.Toggle"])
			.WithCategory("Agent")
			.WithDescription("Turns the agent bridge of TombIDE on or off in the agent settings of the suite, which every tool and window follows.")
			.WithChecked(() => controller.Settings.Get(controller.Tool.Id).Enabled);

	private CommandDescriptor CreateCopySetupCommand()
		=> CommandDescriptor
			.CreateWithoutResult(AgentCommandIds.CopySetup, CommandKind.Action, (_, _) =>
			{
				clipboard.SetText(AgentSetupClipboard.CreateText());

				return Task.CompletedTask;
			})
			.WithTitle(localization["~TombIDE.Agent.CopySetup"])
			.WithCategory("Agent")
			.WithDescription("Copies the configuration entries of every tool of the suite for an AI agent (Claude Code, Codex, Visual Studio Code and others) to the clipboard. They name the programs and the relay argument.");

	// A click is the user's request: a start that fails is shown, and so is a write of the file that fails.
	private async Task ToggleAsync(CommandContext context, CancellationToken cancellationToken)
	{
		bool enabled = !controller.Settings.Get(controller.Tool.Id).Enabled;
		AgentSettingsWriteResult result;

		using (request.Begin())
			result = controller.Settings.Update(controller.Tool.Id, current => current with { Enabled = enabled });

		if (!result.IsSaved)
			await messages.ShowErrorAsync(localization.Format("~TombIDE.Agent.NotSaved", result.Reason ?? string.Empty), localization["~TombIDE.Agent.Caption"], cancellationToken).ConfigureAwait(true);
	}
}
