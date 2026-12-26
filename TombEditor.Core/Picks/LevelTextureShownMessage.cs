using TombLib.LevelData;

namespace TombEditor.Picks;

/// <summary>
/// Sent on the messenger of the program after the texture panel showed another texture of the level. The palette can take its colors from it.
/// </summary>
/// <param name="Texture">The texture, or <see langword="null"/> when the panel shows none.</param>
public sealed record LevelTextureShownMessage(LevelTexture? Texture);
