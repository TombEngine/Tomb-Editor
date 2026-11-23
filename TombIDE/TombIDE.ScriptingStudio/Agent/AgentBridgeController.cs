using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Commands.Mcp;
using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// Runs the agent bridge as the settings say (plan T7, phase 9): the bridge starts when the user turns it on in the Options window and stops when they turn it off or the studio stops,
/// its list of allowed commands follows the permissions as they change, and the command Copy Agent Setup puts the configuration entry for an agent on the clipboard.
/// </summary>
/// <remarks>
/// <para>
/// A project-scoped slice, because the settings and the commands are. The bridge host is one per application (it serves one pipe of the user), so a second TombIDE process finds the name
/// in use and says so. The bridge never starts by itself: the setting is off by default and is a user setting, so a project cannot turn it on. A change of a permission applies to the next call
/// of a running bridge, without a restart.
/// </para>
/// </remarks>
internal sealed class AgentBridgeController(
	AgentBridgeHost bridge,
	ISettings settings,
	CommandHost host,
	ITextClipboard clipboard,
	IMessageBoxService messages,
	IAgentApprovalPrompt prompt,
	ILocalizationService localization,
	ILogger<AgentBridgeController> logger) : IStudioStartupStep, IStudioStopStep, IDisposable
{
	private IDisposable? _registration;
	private bool _isStarted;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Modules;

	/// <summary>Gets the host of the bridge, for the Options window and the tests.</summary>
	internal AgentBridgeHost Bridge => bridge;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.agentBridge", [CreateCopySetupCommand()]);

		// The question that asks the user about an agent speaks the language of the studio.
		if (prompt is AgentApprovalPrompt approval)
			approval.Texts = CreateApprovalTexts();

		settings.SettingChanged += HandleSettingChanged;
		_isStarted = true;

		Apply();

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public async Task StopAsync(CancellationToken cancellationToken)
	{
		settings.SettingChanged -= HandleSettingChanged;
		_isStarted = false;

		await bridge.StopAsync().ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		settings.SettingChanged -= HandleSettingChanged;
		_registration?.Dispose();
	}

	/// <summary>
	/// Writes the setup text of every common agent for the running bridge.
	/// </summary>
	/// <returns>The text, or <see langword="null"/> while the bridge is off.</returns>
	internal string? DescribeSetup()
	{
		var snippets = bridge.GetSnippets();

		return snippets.Count == 0
			? null
			: string.Join(Environment.NewLine + Environment.NewLine, snippets.Select(static snippet => $"{snippet.Agent} - {snippet.Target}{Environment.NewLine}{snippet.Text}"));
	}

	private void HandleSettingChanged(object? sender, SettingChangedEventArgs e)
	{
		if (_isStarted && e.Id.StartsWith("agent.", StringComparison.Ordinal))
			Apply();
	}

	// The rule first, so a command that was just taken away is out of reach before anything else changes.
	private void Apply()
	{
		bridge.AllowRule = AgentSettings.CreateRule(settings);

		if (settings.Get(AgentSettings.Enabled))
		{
			if (bridge.IsRunning)
				return;

			AgentBridgeStartResult result = bridge.Start();

			if (result.IsRunning)
			{
				logger.LogInformation("The agent bridge is on.");

				return;
			}

			logger.LogWarning("The agent bridge did not start: {Outcome} {Message}", result.Outcome, result.Message);

			_ = messages.ConfirmAsync(Describe(result), localization["~TombIDE.Agent.StartFailedCaption"], isRisky: false);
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
			logger.LogWarning(exception, "The agent bridge did not stop cleanly.");
		}
	}

	private string Describe(AgentBridgeStartResult result)
		=> result.Outcome switch
		{
			AgentBridgeStartOutcome.NameInUse => localization["~TombIDE.Agent.NameInUse"],
			AgentBridgeStartOutcome.NoUiDispatcher or AgentBridgeStartOutcome.NoApprovalPrompt => localization["~TombIDE.Agent.NotReady"],
			_ => localization.Format("~TombIDE.Agent.StartFailed", result.Message ?? result.Outcome.ToString())
		};

	private AgentApprovalTexts CreateApprovalTexts()
		=> new()
		{
			Caption = localization["~TombIDE.Agent.Approval.Caption"],
			AllowOnce = localization["~TombIDE.Agent.Approval.AllowOnce"],
			AllowForSession = localization["~TombIDE.Agent.Approval.AllowForSession"],
			Refuse = localization["~TombIDE.Agent.Approval.Refuse"],
			FormatMessage = FormatApproval
		};

	private string FormatApproval(AgentApprovalRequest request)
	{
		var text = new StringBuilder();

		_ = text.AppendLine(localization["~TombIDE.Agent.Approval.Intro"]).AppendLine();
		_ = text.AppendLine(localization.Format("~TombIDE.Agent.Approval.Command", request.Title, request.CommandId));

		if (!string.IsNullOrWhiteSpace(request.Description))
			_ = text.AppendLine(localization.Format("~TombIDE.Agent.Approval.WhatItDoes", request.Description));

		if (request.ArgumentsText is { } arguments)
			_ = text.AppendLine(localization.Format("~TombIDE.Agent.Approval.Arguments", arguments));

		return text.AppendLine().Append(localization.Format("~TombIDE.Agent.Approval.Claim", request.ClientName)).ToString();
	}

	private CommandDescriptor CreateCopySetupCommand()
		=> CommandDescriptor
			.CreateWithoutResult(AgentCommandIds.CopySetup, CommandKind.Action, (_, _) =>
			{
				clipboard.SetText(DescribeSetup() ?? throw new CommandUnavailableException(localization["~TombIDE.Agent.NotRunning"]));

				return Task.CompletedTask;
			})
			.WithTitle(localization["~TombIDE.Agent.CopySetup"])
			.WithCategory("Agent")
			.WithDescription("Copies the configuration entry for an AI agent (Claude Code, Codex and others) to the clipboard. It names this program and the relay argument.")
			.WithAvailability(() => bridge.IsRunning ? null : localization["~TombIDE.Agent.NotRunning"]);
}
