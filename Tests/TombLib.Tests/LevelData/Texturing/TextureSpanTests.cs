using System.Numerics;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Texturing;

/// <summary>
/// A texture stretched over an area (the Group tool and <c>textures.apply</c> with stretch).
/// </summary>
[TestClass]
public class TextureSpanTests
{
    private static readonly Rectangle2 s_tile = new(64.0f, 128.0f, 128.0f, 192.0f);

    [TestMethod]
    public void TheSectorsOfAnAreaShareTheTextureWithoutGapsOrOverlaps()
    {
        TextureArea texture = TextureAreas.FromRectangle(TextureInvisible.Instance, s_tile, 0, false, BlendMode.Normal, false);
        var area = new RectangleInt2(3, 5, 6, 6);
        var parts = new List<Rectangle2>();

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                TextureArea part = TextureSpan.ForSector(texture, area, new VectorInt2(x, z));

                Assert.AreEqual(s_tile, part.ParentArea, "Each part knows the whole texture it belongs to.");
                parts.Add(part.GetRect());
            }
        }

        float covered = parts.Sum(static part => part.Width * part.Height);

        Assert.AreEqual(s_tile.Width * s_tile.Height, covered, 0.01f, "The parts cover the texture once.");
        Assert.AreEqual(s_tile.Start, new Vector2(parts.Min(static part => part.X0), parts.Min(static part => part.Y0)));
        Assert.AreEqual(s_tile.End, new Vector2(parts.Max(static part => part.X1), parts.Max(static part => part.Y1)));

        for (int first = 0; first < parts.Count; first++)
        {
            for (int second = first + 1; second < parts.Count; second++)
                Assert.IsFalse(Overlap(parts[first], parts[second]), $"Parts {first} and {second} overlap.");
        }
    }

    private static bool Overlap(Rectangle2 first, Rectangle2 second)
    {
        const float Epsilon = 0.001f;

        return first.X0 < second.X1 - Epsilon && second.X0 < first.X1 - Epsilon && first.Y0 < second.Y1 - Epsilon && second.Y0 < first.Y1 - Epsilon;
    }
}
