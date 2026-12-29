using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.Extensions.GameData;
using TombLib.Types;
using TombLib.Wad;
using WadTool.Extensions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Copies what the editors of the objects show into the records of the extensions.
/// </summary>
internal static class WadObjectReader
{
    /// <summary>Reads what a static has beside its mesh.</summary>
    /// <param name="wadStatic">The static.</param>
    /// <returns>The copy.</returns>
    public static StaticValues Read(WadStatic wadStatic) => new()
    {
        CollisionBox = Order(wadStatic.CollisionBox),
        VisibilityBox = Order(wadStatic.VisibilityBox),
        Shatters = wadStatic.Shatter,
        ShatterSound = wadStatic.ShatterSoundID,
        Flags = wadStatic.Flags,
        AmbientLight = wadStatic.AmbientLight,
        Lights = [.. wadStatic.Lights.Select(static light => new StaticLight(light.Position, light.Radius, light.Intensity))]
    };

    /// <summary>Reads the sprites of a sprite sequence.</summary>
    /// <param name="sprites">The sprites, whose pictures never change.</param>
    /// <returns>The copies.</returns>
    public static IReadOnlyList<SpriteImage> Read(IEnumerable<WadSprite> sprites)
        => [.. sprites.Select(static sprite => new SpriteImage(WadModelReader.ReadPicture(sprite.Texture.Image)) { Edges = ReadEdges(sprite.Alignment) })];

    private static SpriteEdges ReadEdges(RectangleInt2 alignment)
        => new(alignment.Start.X, alignment.Start.Y, alignment.End.X, alignment.End.Y);

    // The game has the heights the other way round.
    private static WadBox Order(BoundingBox box)
        => new(Vector3.Min(box.Minimum, box.Maximum), Vector3.Max(box.Minimum, box.Maximum));
}
