using TombIDE.Core.Build;
using TombIDE.Core.Sessions;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// A build of levels ended. Each build of the queue tells its own end; one that was canceled while it waited does not.
/// </summary>
/// <param name="Session">The session of Core whose levels were built; a recipient ignores the message of another session.</param>
/// <param name="Request">What was built.</param>
/// <param name="Result">How it ended.</param>
public sealed record LevelsBuiltMessage(ProjectSession Session, BuildRequest Request, BuildResult Result);
