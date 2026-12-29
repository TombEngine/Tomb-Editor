using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// What became of something that an extension asked TombIDE to do with a project.
/// </summary>
/// <param name="Kind">How it ended.</param>
public sealed record ProjectOutcome(OutcomeKind Kind) : Outcome(Kind)
{
	/// <summary>Gets the project as it is now, or <see langword="null"/> when it is not open.</summary>
	public GameProject? Project { get; init; }
}
