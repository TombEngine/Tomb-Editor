#nullable enable

namespace TombEditor.Commands.TexturingAssistant;

/// <summary>
/// The ids of the Queries of the texturing assistant: the tile analysis of a texture page, and the consistency check of the texturing of rooms. Both read and change nothing.
/// </summary>
public static class TexturingAssistantCommandIds
{
    /// <summary>Finds the tiles of a level texture and how their edges join (<see cref="TextureTilesArguments"/>, answering <see cref="TextureTilesResult"/>).</summary>
    public const string Tiles = "textures.tiles";

    /// <summary>Checks the texturing of rooms and suggests fixes (<see cref="TextureCheckArguments"/>, answering <see cref="TextureCheckResult"/>).</summary>
    public const string Check = "textures.check";
}
