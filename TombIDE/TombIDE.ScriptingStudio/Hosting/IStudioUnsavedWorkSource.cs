namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// A part of the studio that can tell, without asking the user, whether closing TombIDE would lose work (unsaved documents).
/// </summary>
/// <remarks>
/// Register it as a scoped service, usually on the same class as an <see cref="IStudioCloseParticipant"/>. The host uses it when the system ends the
/// session (shutdown, task manager), where a prompt cannot be waited for: with no unsaved work the window closes at once.
/// </remarks>
public interface IStudioUnsavedWorkSource
{
	/// <summary>
	/// Gets a value indicating whether closing TombIDE now would lose work.
	/// </summary>
	bool HasUnsavedWork { get; }
}
