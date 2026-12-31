using System;
using System.Threading.Tasks;

namespace TombIDE.Presentation.Shell.Studio;

/// <summary>
/// What became of the scripts after a change of the project that they follow, such as a new level. The change of the project stays whatever the scripts do.
/// </summary>
/// <param name="Kind">Whether the scripts were changed.</param>
/// <param name="Failure">Why they were not, for <see cref="ScriptStepKind.Failed"/>.</param>
public sealed record ScriptStepResult(ScriptStepKind Kind, Exception? Failure = null)
{
	/// <summary>Gets the result of a change that the scripts have nothing to follow.</summary>
	public static ScriptStepResult NotNeeded { get; } = new(ScriptStepKind.NotNeeded);

	/// <summary>Gets a value indicating whether the studio took the request and found nothing in the scripts that it could change.</summary>
	public bool ChangedNothing { get; init; }

	/// <summary>Gets a value indicating whether the scripts took a new level only in part: its entry or its name is not there.</summary>
	public bool IsIncomplete { get; init; }

	/// <summary>
	/// Runs a request to the scripts and gives a failure back instead of throwing it.
	/// </summary>
	/// <param name="request">The request, which tells whether the scripts were changed.</param>
	/// <returns>What became of the request.</returns>
	public static async Task<ScriptStepResult> OfAsync(Func<Task<bool>> request)
	{
		try
		{
			bool isChanged = await request().ConfigureAwait(true);

			return new ScriptStepResult(ScriptStepKind.Done) { ChangedNothing = !isChanged };
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			return new ScriptStepResult(ScriptStepKind.Failed, exception);
		}
	}
}

/// <summary>
/// Whether the scripts followed a change of the project.
/// </summary>
public enum ScriptStepKind
{
	/// <summary>The change needs nothing of the scripts, or was asked to leave them alone.</summary>
	NotNeeded,

	/// <summary>The Scripting Studio took the request.</summary>
	Done,

	/// <summary>The project has no Scripting Studio, which writes the scripts.</summary>
	NoStudio,

	/// <summary>The Scripting Studio could not change the scripts.</summary>
	Failed
}
