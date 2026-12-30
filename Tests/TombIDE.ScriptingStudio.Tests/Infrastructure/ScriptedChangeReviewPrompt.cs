using TombIDE.ScriptingStudio.Features.ChangeReview;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// A prompt for the review of a proposed change that answers from a function and keeps what it was shown, so a test checks what the user would have seen and chooses the hunks.
/// </summary>
internal sealed class ScriptedChangeReviewPrompt : IChangeReviewPrompt
{
	/// <summary>Gets the changes that were shown, in order.</summary>
	public List<ChangeReviewModel> Shown { get; } = [];

	/// <summary>Gets or sets the answer: it may change the hunks of the model, and returns whether the user applies. By default the user applies every hunk.</summary>
	public Func<ChangeReviewModel, Task<bool>> Answer { get; set; } = static _ => Task.FromResult(true);

	/// <summary>Gets or sets a value indicating whether another window is open.</summary>
	public bool IsBlocked { get; set; }

	/// <inheritdoc/>
	public Task<bool> ShowAsync(ChangeReviewModel model, CancellationToken cancellationToken)
	{
		lock (Shown)
			Shown.Add(model);

		return Answer(model);
	}
}
