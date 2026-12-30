using TombLib.Extensions;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Why something is not done with a project.
/// </summary>
/// <param name="Kind">The reason for the extension.</param>
/// <param name="Reason">The reason for the user.</param>
internal sealed record ProjectRefusal(RefusalKind Kind, string Reason)
{
	/// <summary>
	/// Puts the refusal into an outcome.
	/// </summary>
	/// <typeparam name="T">The type of the outcome.</typeparam>
	/// <param name="outcome">An outcome that is refused.</param>
	/// <returns>The outcome with the reasons.</returns>
	public T On<T>(T outcome)
		where T : Outcome
		=> outcome with { Refusal = Kind, Reason = Reason };
}
