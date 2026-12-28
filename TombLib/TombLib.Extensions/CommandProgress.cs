namespace TombLib.Extensions;

/// <summary>
/// How far a command is that takes long.
/// </summary>
/// <param name="Text">What it does now, as a text for the user.</param>
/// <param name="Share">The part that is done, from 0 to 1, or <see langword="null"/> when nobody knows.</param>
public sealed record CommandProgress(string Text, double? Share = null);
