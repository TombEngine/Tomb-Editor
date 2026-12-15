using TombIDE.ScriptingStudio.Agent;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// A prompt for the review of an agent change that answers from a function and keeps what it was shown, so a test checks what the user would have seen and chooses the hunks.
/// </summary>
internal sealed class ScriptedAgentChangePrompt : IAgentChangePrompt
{
	/// <summary>Gets the changes that were shown, in order.</summary>
	public List<AgentChangeModel> Shown { get; } = [];

	/// <summary>Gets or sets the answer: it may change the hunks of the model, and returns whether the user applies. By default the user applies every hunk.</summary>
	public Func<AgentChangeModel, Task<bool>> Answer { get; set; } = static _ => Task.FromResult(true);

	/// <inheritdoc/>
	public Task<bool> ShowAsync(AgentChangeModel model, CancellationToken cancellationToken)
	{
		lock (Shown)
			Shown.Add(model);

		return Answer(model);
	}
}
