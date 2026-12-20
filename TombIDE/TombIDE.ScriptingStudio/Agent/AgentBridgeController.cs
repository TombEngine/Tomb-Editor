using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.Commands;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The agent bridge in the life of a studio: it starts the controller that runs the bridge as the agent settings of the suite say, moves the agent settings of an earlier version into
/// that file once, and gives the user the switch of TombIDE and the one Copy Agent Setup of the suite as commands.
/// </summary>
/// <remarks>
/// <para>
/// A project-scoped step, because the commands are; it runs once the agent commands have registered, so the commands an agent can reach are complete. The bridge host is one per
/// container and serves one pipe of the user, so a second TombIDE finds the name in use. The bridge never starts by itself: the switch is off by default and lives in a file of the
/// Windows account, so a project cannot turn it on.
/// </para>
/// </remarks>
internal sealed partial class AgentBridgeController(
	AgentToolController controller,
	AgentBridgeUserRequest request,
	CommandHost host,
	IStudioClipboard clipboard,
	IMessageBoxService messages,
	ILocalizationService localization,
	StudioSettingsOptions options,
	ILogger<AgentBridgeController> logger) : IStudioStartupStep, IStudioStopStep, IDisposable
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
		MoveInEarlierSettings();

		_registration = host.Register("studio.agentBridge", [CreateToggleCommand(), CreateCopySetupCommand()]);

		controller.Settings.Changed += HandleSettingsChanged;
		controller.Settings.StartWatching();
		controller.Start();
		_isStarted = true;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public async Task StopAsync(CancellationToken cancellationToken)
	{
		controller.Settings.Changed -= HandleSettingsChanged;
		_isStarted = false;

		await controller.StopAsync().ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		controller.Settings.Changed -= HandleSettingsChanged;
		controller.Dispose();
		_registration?.Dispose();
	}

	[LoggerMessage(Level = LogLevel.Information, Message = "The agent settings of an earlier version moved into {File}.")]
	private static partial void LogMovedIn(ILogger logger, string file);

	[LoggerMessage(Level = LogLevel.Warning, Message = "The agent settings of an earlier version did not move into the agent settings of the suite: {Reason}")]
	private static partial void LogNotMovedIn(ILogger logger, string? reason);

	// Earlier versions kept the switch and the permissions in an account file of TombIDE. They move once, when the suite file has no entry for TombIDE yet, and the old file stays as it is.
	private void MoveInEarlierSettings()
	{
		if (options.EarlierAgentSettingsFile is not { } earlierFile || controller.Settings.Contains(controller.Tool.Id))
			return;

		AgentSettingsWriteResult result = controller.Settings.MoveInEarlierSettings(
			controller.Tool.Id,
			() => StudioAgentDefinition.ReadEarlierSettings(earlierFile, controller.Permissions));

		if (!result.IsSaved)
			LogNotMovedIn(logger, result.Reason);
		else if (controller.Settings.Contains(controller.Tool.Id))
			LogMovedIn(logger, controller.Settings.FilePath);
	}

	// The check mark of the switch follows the file, which the Options window, another window or another tool of the suite may write.
	private void HandleSettingsChanged(object? sender, EventArgs e)
	{
		if (_isStarted)
			host.RaiseCommandStateChanged(AgentCommandIds.Toggle);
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
