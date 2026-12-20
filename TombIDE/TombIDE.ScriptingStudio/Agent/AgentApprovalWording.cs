using System.Text;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The words of the question that asks the user before an agent runs a command, in the language of TombIDE: the same for the bridge of the studio and the bridge of the shell.
/// </summary>
public static class AgentApprovalWording
{
	/// <summary>
	/// Creates the texts of the approval question.
	/// </summary>
	/// <param name="localization">The texts of the application.</param>
	/// <returns>The texts, which read the localization when the question is asked.</returns>
	public static AgentApprovalTexts Create(ILocalizationService localization)
		=> new()
		{
			Caption = localization["~TombIDE.Agent.Approval.Caption"],
			AllowOnce = localization["~TombIDE.Agent.Approval.AllowOnce"],
			AllowForSession = localization["~TombIDE.Agent.Approval.AllowForSession"],
			Refuse = localization["~TombIDE.Agent.Approval.Refuse"],
			FormatMessage = request => FormatMessage(localization, request)
		};

	private static string FormatMessage(ILocalizationService localization, AgentApprovalRequest request)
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
}
