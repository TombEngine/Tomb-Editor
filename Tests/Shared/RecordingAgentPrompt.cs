using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.AgentBridge;

namespace TestSupport;

/// <summary>
/// The question that asks the user before an agent runs a command, as the agent tests of the tools put it in place of the dialog: it records every question and denies it, so a
/// test sees whether the agent was asked at all.
/// </summary>
internal sealed class RecordingAgentPrompt : IAgentApprovalPrompt
{
    private readonly List<AgentApprovalRequest> _requests = [];

    /// <summary>Gets a copy of the questions asked so far, in the order they were asked.</summary>
    public IReadOnlyList<AgentApprovalRequest> Requests
    {
        get
        {
            lock (_requests)
                return [.. _requests];
        }
    }

    /// <inheritdoc />
    public Task<AgentApprovalDecision> AskAsync(AgentApprovalRequest request, CancellationToken cancellationToken)
    {
        lock (_requests)
            _requests.Add(request);

        return Task.FromResult(AgentApprovalDecision.Deny);
    }
}
