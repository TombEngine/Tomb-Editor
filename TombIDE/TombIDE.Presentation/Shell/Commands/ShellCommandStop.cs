namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// Why a command of the shell did not do its work, though nothing unexpected happened. The user knows it already, from the page or because they cancelled it.
/// </summary>
/// <param name="Reason">The reason in the language of the user, or <see langword="null"/> when the command could not run.</param>
/// <param name="IsCanceled">Whether the user stopped the work.</param>
/// <param name="HasFailed">Whether the work began and went wrong.</param>
public sealed record ShellCommandStop(string? Reason, bool IsCanceled = false, bool HasFailed = false)
{
	/// <summary>Gets the answer of a command that could not run.</summary>
	public static ShellCommandStop CannotRun { get; } = new((string?)null);
}
