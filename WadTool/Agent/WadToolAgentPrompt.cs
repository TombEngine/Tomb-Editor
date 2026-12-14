#nullable enable

using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.AgentBridge;

namespace WadTool.Agent;

/// <summary>
/// The question that asks the user before an agent runs a command, with two checks in front of it: the switch of the settings file, and the user's own work.
/// </summary>
/// <remarks>
/// The box is not shown when another window turned the bridge off (the call is refused), and not while the user runs a command or answers a question: it waits until they are done, so an
/// agent that retries never puts a box over a dialog of the user (DECISIONS-SUITE G.27). The wait ends with the time limit of the approval, which counts as a refusal.
/// </remarks>
public sealed class WadToolAgentPrompt : IAgentApprovalPrompt
{
    private readonly IAgentApprovalPrompt _inner;
    private readonly WadToolAgentSwitch _switch;
    private readonly WadToolRunActivity _activity;

    /// <summary>Initializes a new instance of the <see cref="WadToolAgentPrompt"/> class.</summary>
    /// <param name="inner">The question that is asked once the checks pass.</param>
    /// <param name="agentSwitch">Reads the switch of the settings file.</param>
    /// <param name="activity">Tells whether the user is busy.</param>
    public WadToolAgentPrompt(IAgentApprovalPrompt inner, WadToolAgentSwitch agentSwitch, WadToolRunActivity activity)
    {
        _inner = inner;
        _switch = agentSwitch;
        _activity = activity;
    }

    /// <inheritdoc />
    public async Task<AgentApprovalDecision> AskAsync(AgentApprovalRequest request, CancellationToken cancellationToken)
    {
        if (!_switch.IsAllowed())
            return AgentApprovalDecision.Deny;

        await _activity.WhenIdleAsync(cancellationToken).ConfigureAwait(true);

        // The user may have turned the bridge off in another window while this one waited.
        if (!_switch.IsAllowed())
            return AgentApprovalDecision.Deny;

        return await _inner.AskAsync(request, cancellationToken).ConfigureAwait(true);
    }
}
