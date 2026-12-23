using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// Asks the user whether an agent may run a command. The bridge never starts without one.
/// </summary>
/// <remarks>
/// <para>
/// The bridge calls it before the first run of each listed action in a session that the mode of the tool does not run without a question, on the thread that runs the handlers of the command
/// host (the UI thread), one question at a time. An answer that does not arrive within the approval time limit, an exception and a
/// canceled token all end the call as refused, so the prompt must close itself when its token is canceled.
/// </para>
/// <para>
/// The prompt must show <see cref="AgentApprovalRequest.ClientName"/> as a claim of the client, never as proof of who asks.
/// </para>
/// </remarks>
public interface IAgentApprovalPrompt
{
    /// <summary>Asks the user.</summary>
    /// <param name="request">The command, its arguments and the name the client gave itself.</param>
    /// <param name="cancellationToken">Canceled when the bridge stops waiting for an answer.</param>
    /// <returns>The decision of the user.</returns>
    Task<AgentApprovalDecision> AskAsync(AgentApprovalRequest request, CancellationToken cancellationToken);
}
