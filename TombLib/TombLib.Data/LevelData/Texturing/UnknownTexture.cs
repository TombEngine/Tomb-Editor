#nullable enable

using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// Stands for the texture of a copied face that the level of the target does not have. No level has this texture, so a face never gets it (<see cref="SectorLooks.TakeOver"/>). A face without a
/// texture is something else: it has none in its own level either.
/// </summary>
public sealed class UnknownTexture : Texture
{
    private UnknownTexture()
    { }

    /// <summary>Gets the only one.</summary>
    public static UnknownTexture Instance { get; } = new();

    /// <inheritdoc/>
    public override Texture Clone()
        => this;
}
