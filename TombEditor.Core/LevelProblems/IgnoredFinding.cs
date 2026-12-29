namespace TombEditor.LevelProblems;

/// <summary>Tells how a problem of the level is ignored.</summary>
/// <param name="InRoom">Whether its message is ignored in its room, or else in the whole level.</param>
/// <param name="Note">Why, in the words of the user, or an empty text.</param>
public sealed record IgnoredFinding(bool InRoom, string Note);
