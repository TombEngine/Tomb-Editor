namespace TombIDE.Extensions;

/// <summary>
/// What became of something that an extension asked TombIDE to do with a project.
/// </summary>
/// <param name="Kind">How it ended.</param>
/// <param name="Reason">Why it was refused, in the language of TombIDE, to show to the user; otherwise empty.</param>
public sealed record ProjectOutcome(ProjectOutcomeKind Kind, string Reason = "")
{
	/// <summary>Gets the project as it is now, or <see langword="null"/> when it is not open.</summary>
	public GameProject? Project { get; init; }
}

/// <summary>
/// How something that an extension asked for ended.
/// </summary>
public enum ProjectOutcomeKind
{
	/// <summary>It was done.</summary>
	Done,

	/// <summary>There was nothing to do.</summary>
	Unchanged,

	/// <summary>TombIDE or the user did not allow it, or it failed. <see cref="ProjectOutcome.Reason"/> says why.</summary>
	Refused
}
