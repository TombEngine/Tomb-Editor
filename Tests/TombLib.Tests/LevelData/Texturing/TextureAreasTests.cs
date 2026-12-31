using System.Numerics;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Texturing;

/// <summary>
/// The texture areas that the texturing commands make from a rectangle of a texture, turned and mirrored.
/// </summary>
[TestClass]
public class TextureAreasTests
{
    private static readonly Rectangle2 s_tile = new(64.0f, 128.0f, 128.0f, 192.0f);

    [TestMethod]
    public void TurningAndMirroringATextureKeepsItsRectangle_AndFourTurnsAreNone()
    {
        TextureArea upright = TextureAreas.FromRectangle(TextureInvisible.Instance, s_tile, 0, false, BlendMode.Additive, true);

        Assert.AreEqual(new Vector2(s_tile.X0, s_tile.Y1), upright.TexCoord0, "The first corner is the bottom left, as the texture panel orders a dragged rectangle.");
        Assert.AreEqual(s_tile.Start, upright.TexCoord1);
        Assert.AreEqual((BlendMode.Additive, true), (upright.BlendMode, upright.DoubleSided));

        for (int turns = 0; turns < 8; turns++)
        {
            foreach (bool mirror in new[] { false, true })
                Assert.AreEqual(s_tile, TextureAreas.FromRectangle(TextureInvisible.Instance, s_tile, turns, mirror, BlendMode.Normal, false).GetRect());
        }

        CollectionAssert.AreEqual(upright.TexCoords, TextureAreas.FromRectangle(TextureInvisible.Instance, s_tile, 4, false, BlendMode.Additive, true).TexCoords);
        Assert.AreNotEqual(upright.TexCoord0, TextureAreas.FromRectangle(TextureInvisible.Instance, s_tile, 1, false, BlendMode.Additive, true).TexCoord0);
    }
}
