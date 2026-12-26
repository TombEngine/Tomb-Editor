using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// Shows a change that an agent proposes and lets the user choose which hunks to apply.
/// </summary>
internal interface IAgentChangePrompt
{
	/// <summary>
	/// Shows the change and waits for the decision of the user.
	/// </summary>
	/// <param name="model">The change; the prompt sets <see cref="AgentHunk.IsAccepted"/> of each hunk to the choice of the user.</param>
	/// <param name="cancellationToken">A token that closes the prompt and counts as a rejection.</param>
	/// <returns><see langword="true"/> when the user chose to apply the accepted hunks; <see langword="false"/> when the user rejected the change.</returns>
	Task<bool> ShowAsync(AgentChangeModel model, CancellationToken cancellationToken);
}
