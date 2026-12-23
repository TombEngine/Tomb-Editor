using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Texturing;

/// <summary>
/// The move of the texturing that uses one area of a texture to another area, which Remap texture of the editor and <c>textures.replace</c> share: the faces and frames whose corners lie inside
/// the source area move to the destination, scaled, and the others stay.
/// </summary>
[TestClass]
public class TextureAreaRemapTests
{
    private static readonly Texture s_source = new PlainTexture();
    private static readonly Texture s_destination = new PlainTexture();

    private static TextureArea Square(Texture texture, float x, float y, float size)
        => new()
        {
            Texture = texture,
            TexCoord0 = new Vector2(x, y + size),
            TexCoord1 = new Vector2(x, y),
            TexCoord2 = new Vector2(x + size, y),
            TexCoord3 = new Vector2(x + size, y + size),
            ParentArea = new Rectangle2(x, y, x + size, y + size)
        };

    [TestMethod]
    public void AFaceInsideTheSourceAreaMovesToTheDestination_WithItsParentArea()
    {
        var remap = new TextureAreaRemap(s_source, new Rectangle2(64, 0, 128, 64), s_destination, new Vector2(0, 128), 1.0f);
        TextureArea moved = remap.Apply(Square(s_source, 64, 0, 64));

        Assert.AreEqual(s_destination, moved.Texture);
        Assert.AreEqual(new Vector2(0, 192), moved.TexCoord0);
        Assert.AreEqual(new Vector2(64, 128), moved.TexCoord2);
        Assert.AreEqual(new Rectangle2(0, 128, 64, 192), moved.ParentArea);
        Assert.AreEqual(new Rectangle2(0, 128, 64, 192), remap.DestinationArea);
    }

    [TestMethod]
    public void APartOfTheSourceAreaIsScaledFromItsCorner_AndLosesItsParentArea()
    {
        var remap = new TextureAreaRemap(s_source, new Rectangle2(0, 0, 64, 64), s_destination, new Vector2(128, 128), 2.0f);
        TextureArea quarter = Square(s_source, 32, 32, 32);
        TextureArea moved = remap.Apply(quarter);

        Assert.IsTrue(remap.Matches(quarter));
        Assert.AreEqual(new Rectangle2(128, 128, 256, 256), remap.DestinationArea);
        Assert.AreEqual(new Vector2(192, 256), moved.TexCoord0);
        Assert.AreEqual(new Vector2(256, 192), moved.TexCoord2);
        Assert.AreEqual(Rectangle2.Zero, moved.ParentArea);
    }

    [TestMethod]
    public void AFaceOfAnotherTextureOrOutsideTheAreaDoesNotMatch()
    {
        var remap = new TextureAreaRemap(s_source, new Rectangle2(0, 0, 64, 64), s_destination, Vector2.Zero, 1.0f);

        Assert.IsFalse(remap.Matches(Square(s_destination, 0, 0, 64)));
        Assert.IsFalse(remap.Matches(Square(s_source, 32, 32, 64)));
        Assert.IsTrue(remap.Matches(Square(s_source, 0, 0, 64)), "The borders of the area are inside it.");
    }

    [TestMethod]
    public void TheFacesOfARoomAreCountedAndMoved_AndWithoutADestinationTheyLoseTheirTexture()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        Room room = builder.AddRoom("Room", 4, 4, slot: 0).Room;

        builder.Build();

        room.Sectors[1, 1].SetFaceTexture(SectorFace.Floor, Square(s_source, 0, 0, 64));
        room.Sectors[2, 1].SetFaceTexture(SectorFace.Floor, Square(s_source, 64, 0, 64));
        room.Sectors[1, 2].SetFaceTexture(SectorFace.Floor, Square(s_source, 0, 0, 32));

        var remap = new TextureAreaRemap(s_source, new Rectangle2(0, 0, 64, 64), null, Vector2.Zero, 1.0f);

        Assert.AreEqual(2, remap.CountIn(room));
        Assert.AreEqual(2, remap.ApplyTo(room));
        Assert.AreEqual(0, remap.CountIn(room));
        Assert.IsNull(room.Sectors[1, 1].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.AreEqual(s_source, room.Sectors[2, 1].GetFaceTexture(SectorFace.Floor).Texture);
    }

    [TestMethod]
    public void TheFramesOfAnimatedSetsMove_OrAreRemovedWithoutADestination()
    {
        AnimatedTextureSet Set() => new()
        {
            Frames =
            [
                new AnimatedTextureFrame { Texture = s_source, TexCoord0 = new(0, 64), TexCoord1 = new(0, 0), TexCoord2 = new(64, 0), TexCoord3 = new(64, 64) },
                new AnimatedTextureFrame { Texture = s_source, TexCoord0 = new(64, 64), TexCoord1 = new(64, 0), TexCoord2 = new(128, 0), TexCoord3 = new(128, 64) }
            ]
        };

        AnimatedTextureSet moved = Set();
        AnimatedTextureSet removed = Set();

        Assert.AreEqual(1, new TextureAreaRemap(s_source, new Rectangle2(0, 0, 64, 64), s_destination, new Vector2(256, 0), 1.0f).ApplyTo([moved]));
        Assert.AreEqual(s_destination, moved.Frames[0].Texture);
        Assert.AreEqual(new Vector2(256, 64), moved.Frames[0].TexCoord0);
        Assert.AreEqual(s_source, moved.Frames[1].Texture);

        Assert.AreEqual(1, new TextureAreaRemap(s_source, new Rectangle2(0, 0, 64, 64), null, Vector2.Zero, 1.0f).ApplyTo([removed]));
        Assert.AreEqual(1, removed.Frames.Count);
        Assert.AreEqual(new Vector2(64, 64), removed.Frames[0].TexCoord0);
    }

    private sealed class PlainTexture : Texture
    {
        public override Texture Clone()
            => this;
    }
}
