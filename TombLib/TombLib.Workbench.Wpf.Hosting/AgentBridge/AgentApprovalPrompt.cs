using System;
using System.Threading;
using System.Threading.Tasks;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.Modal;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Dialogs;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The approval question of the agent bridge as a message box: allow once, allow the command for the session, allow every listed command for the session, or refuse.
/// </summary>
/// <remarks>
/// <para>
/// Refuse is the button Enter and Escape answer and the answer of a closed box, so the safe choice is the default. The box closes
/// itself when the bridge stops waiting (the token is canceled), which counts as a refusal.
/// </para>
/// <para>
/// One question is open at a time in the process, whichever prompt asks it: TombIDE has a prompt for the bridge of its projects and one for the
/// bridge of each open project, and their boxes open in one window. A second request (two agents, two bridges, or one agent calling two listed
/// commands) waits for the first to be answered, so the answers keep their order and a box never opens inside another's modal loop. The token
/// of a request (the approval timeout of the bridge) runs from the call, so a request that waits too long behind another is refused without a box.
/// </para>
/// <para>
/// The command, its description and its arguments are shown as the agent sent them, and the name of the client as a claim, so the
/// user decides on what will run and not on who says it asks.
/// </para>
/// </remarks>
public sealed class AgentApprovalPrompt : IAgentApprovalPrompt
{
    private static readonly SemaphoreSlim s_oneAtATime = new(1, 1);

    private readonly IMessageBoxService _messages;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentApprovalPrompt"/> class.
    /// </summary>
    /// <param name="messages">Shows the question.</param>
    /// <param name="texts">The texts of the question, or <see langword="null"/> for English.</param>
    public AgentApprovalPrompt(IMessageBoxService messages, AgentApprovalTexts? texts = null)
    {
        _messages = messages;
        Texts = texts ?? new AgentApprovalTexts();
    }

    /// <summary>Gets or sets the texts of the question, which the studio assigns again after a language switch.</summary>
    public AgentApprovalTexts Texts { get; set; }

    /// <inheritdoc />
    public async Task<AgentApprovalDecision> AskAsync(AgentApprovalRequest request, CancellationToken cancellationToken)
    {
        AgentApprovalTexts texts = Texts;

        MessageBoxButton<AgentApprovalDecision>[] buttons =
        [
            new(texts.AllowOnce, AgentApprovalDecision.AllowOnce),
            new(texts.AllowForSession, AgentApprovalDecision.AllowForSession),
            new(texts.AllowAll, AgentApprovalDecision.AllowAllForSession),
            new(texts.Refuse, AgentApprovalDecision.Deny, ModalButtonRoles.Default | ModalButtonRoles.Cancel)
        ];

        try
        {
            await s_oneAtATime.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return AgentApprovalDecision.Deny;
        }

        try
        {
            return await _messages.ShowAsync(texts.FormatMessage(request), texts.Caption, MessageBoxIcon.Warning, buttons, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return AgentApprovalDecision.Deny;
        }
        finally
        {
            s_oneAtATime.Release();
        }
    }
}
