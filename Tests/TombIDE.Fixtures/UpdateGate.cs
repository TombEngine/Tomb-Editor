namespace TombIDE.Fixtures;

/// <summary>
/// The oldest version of an engine that can be updated automatically, and the message when it is older.
/// </summary>
/// <param name="Minimum">The oldest version that can be updated.</param>
/// <param name="BelowMinimum">A version just below <paramref name="Minimum"/>.</param>
/// <param name="BlockReason">The message for a version below the minimum.</param>
public sealed record UpdateGate(string Minimum, string BelowMinimum, string BlockReason);
