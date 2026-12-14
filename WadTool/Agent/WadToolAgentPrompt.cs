#nullable enable

using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.AgentBridge;
using TombLib.WPF.Services.Abstract;

namespace WadTool.Agent;

/// <summary>
/// The question that asks the user before an agent runs a command, with two checks in front of it: the switch of the settings file, and the user's own work.
/// </summary>
/// <remarks>
/// The box is not shown when the settings file does not say on: the prompt throws, which the library logs and answers with its own wording ("could not ask for approval ... a later call asks
/// again") and no cooldown; the plain text reaches only the log (DECISIONS-SUITE G.33, G.34). The box is not shown while the user runs a command or answers a question: it waits until they are done, so an
/// agent that retries never puts a box over a dialog of the user (DECISIONS-SUITE G.27). The wait ends with the time limit of the approval, which counts as a refusal.
/// </remarks>
public sealed class WadToolAgentPrompt : IAgentApprovalPrompt
{
    private readonly IAgentApprovalPrompt _inner;
    private readonly WadToolAgentSwitch _switch;
    private readonly WadToolRunActivity _activity;
    private readonly ILocalizationService _text;

    /// <summary>Initializes a new instance of the <see cref="WadToolAgentPrompt"/> class.</summary>
    /// <param name="inner">The question that is asked once the checks pass.</param>
    /// <param name="agentSwitch">Reads the switch of the settings file.</param>
    /// <param name="activity">Tells whether the user is busy.</param>
    /// <param name="text">The text of the refusal.</param>
    public WadToolAgentPrompt(IAgentApprovalPrompt inner, WadToolAgentSwitch agentSwitch, WadToolRunActivity activity, ILocalizationService text)
    {
        _text = text;
        _inner = inner;
        _switch = agentSwitch;
        _activity = activity;
    }

    /// <inheritdoc />
    public async Task<AgentApprovalDecision> AskAsync(AgentApprovalRequest request, CancellationToken cancellationToken)
    {
        RequireAllowed();

        await _activity.WhenIdleAsync(cancellationToken).ConfigureAwait(true);

        // The user may have turned the bridge off in another window while this one waited.
        RequireAllowed();

        var decision = await _inner.AskAsync(request, cancellationToken).ConfigureAwait(true);

        // ... or while the user read the question, which can take a minute: an answer of yes counts only when the file still says on.
        if (decision is not AgentApprovalDecision.Deny)
            RequireAllowed();

        return decision;
    }

    // The refusal is an exception, not a Deny: the library records a cooldown of 30 seconds for a Deny and tells the agent that the user refused, while a callback that throws ends the call without
    // a cooldown and the next call asks again (DECISIONS-SUITE G.33). A file that another window is saving at this moment then costs one refused call.
    private void RequireAllowed()
    {
        if (!_switch.IsAllowed())
            throw new AgentRunRefusedException(_text["~WadToolCommands.AgentSwitchedOff"]);
    }
}
