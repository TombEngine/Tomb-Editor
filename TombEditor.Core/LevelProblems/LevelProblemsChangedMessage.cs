namespace TombEditor.LevelProblems;

/// <summary>
/// Sent on the messenger of the program, on the UI thread, after the checks found other problems in the level of the current session, after other messages are ignored in it, and once when the level is changed after that
/// (<see cref="ILevelProblemList.IsOutdated"/>). A session whose level was closed sends nothing more.
/// </summary>
public sealed record LevelProblemsChangedMessage;
