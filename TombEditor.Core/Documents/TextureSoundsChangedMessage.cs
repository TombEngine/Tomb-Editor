namespace TombEditor.Documents;

/// <summary>
/// Sent by the level document of the current level session (<see cref="ILevelDocument.Announce{TChange}"/>) after the sounds of the textures of the level changed.
/// </summary>
public sealed record TextureSoundsChangedMessage : ILevelChange;
