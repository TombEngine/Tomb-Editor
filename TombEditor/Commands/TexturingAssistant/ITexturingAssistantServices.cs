#nullable enable

namespace TombEditor.Commands.TexturingAssistant;

/// <summary>
/// The Queries of the texturing assistant. Each reads the editor when it runs, shows nothing and changes nothing: an argument that names something that does not exist throws
/// <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>, and a texture that is not loaded throws <see cref="CommandRefusedException"/>.
/// </summary>
public interface ITexturingAssistantServices
{
    /// <summary>Finds the tiles of a level texture and how their edges join.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The tiles.</returns>
    TextureTilesResult Tiles(TextureTilesArguments arguments);

    /// <summary>Checks the texturing of rooms.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The findings.</returns>
    TextureCheckResult Check(TextureCheckArguments arguments);
}
