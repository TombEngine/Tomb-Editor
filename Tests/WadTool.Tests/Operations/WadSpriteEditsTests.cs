using System.IO;
using TestSupport;
using TombLib.Wad;
using WadTool.Operations;

namespace WadTool.Tests.Operations;

/// <summary>The sprites that the sprite editor makes of image files, with the alignment of its fields.</summary>
[TestClass]
public sealed class WadSpriteEditsTests
{
    [TestMethod]
    public void ANewSpriteStandsCenteredOnItsPoint_AndAnotherAlignmentIsCountedFromTheImage()
    {
        string folder = Directory.CreateTempSubdirectory("wad-sprite-tests").FullName;
        string wide = Path.Combine(folder, "wide.png");
        string broken = Path.Combine(folder, "broken.png");

        try
        {
            WadFixture.GradientTexture(12, 4, 2).Image.SaveToFile(wide);
            File.WriteAllText(broken, "not an image");

            var sprite = WadSpriteEdits.Load(wide, SpriteAlignment.New);

            Assert.AreEqual((-30, -20, 30, 0), Rectangle(sprite), "Five units to a pixel.");

            new SpriteAlignment(WadSprite.HorizontalAlignment.Right, WadSprite.VerticalAlignment.Center, 1.0f).Apply(ref sprite);
            Assert.AreEqual((-12, -2, 0, 2), Rectangle(sprite));

            new SpriteAlignment(WadSprite.HorizontalAlignment.Left, WadSprite.VerticalAlignment.Top, 2.0f).Apply(ref sprite);
            Assert.AreEqual((0, 0, 24, 8), Rectangle(sprite));

            bool failed = false;

            try
            {
                _ = WadSpriteEdits.Load(broken, SpriteAlignment.New);
            }
            catch (Exception)
            {
                failed = true;
            }

            Assert.IsTrue(failed, "A file that is no image makes no sprite.");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static (int Left, int Top, int Right, int Bottom) Rectangle(WadSprite sprite)
        => (sprite.Alignment.X0, sprite.Alignment.Y0, sprite.Alignment.X1, sprite.Alignment.Y1);
}
