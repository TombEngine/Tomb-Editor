using System.Collections.Generic;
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

	/// <summary>Gets what the user should know although it was done, in the language of the user.</summary>
	public IReadOnlyList<string> Warnings { get; init; } = [];

	/// <summary>
	/// Gets the file names of the programs that <see cref="IProjectGame.StopAsync"/> stopped, such as <c>TombEngine.exe</c>. When some could not be stopped, it is refused, and these are the ones that ended all
	/// the same.
	/// </summary>
	public IReadOnlyList<string> StoppedPrograms { get; init; } = [];
}
