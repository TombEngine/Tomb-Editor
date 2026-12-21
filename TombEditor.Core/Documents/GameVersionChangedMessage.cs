namespace TombEditor.Documents;

/// <summary>
/// Sent by the level document of the current level session (<see cref="ILevelDocument.Announce{TChange}"/>) after the game version of the level, or the extra blending modes or
/// reverb presets of the game, changed.
/// </summary>
public sealed record GameVersionChangedMessage : ILevelChange;
