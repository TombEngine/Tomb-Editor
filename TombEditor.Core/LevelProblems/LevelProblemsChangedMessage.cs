namespace TombEditor.LevelProblems;

/// <summary>
/// Sent on the messenger of the program, on the UI thread, when the checks of the level of the current session begin and when they end, whether or not they were stopped (<see cref="ILevelProblemList.LastEnd"/>), after other messages
/// are ignored in it, and once when the level is changed after a check (<see cref="ILevelProblemList.IsOutdated"/>). A session whose level was closed sends nothing more.
/// </summary>
public sealed record LevelProblemsChangedMessage;
