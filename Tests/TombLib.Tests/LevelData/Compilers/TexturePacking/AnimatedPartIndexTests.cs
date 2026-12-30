using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers.TexturePacking;

/// <summary>Finding the animation of a part of a frame among many. The result must be that of a look at all of them, because it decides which texture info a face gets.</summary>
[TestClass]
public sealed class AnimatedPartIndexTests
{
    private const int FrameSize = 64;

    private readonly Level _level = new() { Settings = { GameVersion = TRVersion.Game.TR4 } };
    private readonly LevelTexture _texture;
    private readonly AnimatedTextureSet[] _sets;

    public AnimatedPartIndexTests()
    {
        _texture = new LevelTexture(_level.Settings, "parts.png");

        // The second set has the same first frame.
        _sets = [CreateSet(0, 1, 2), CreateSet(0, 3)];
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ARandomPartGetsTheAnimationThatALookAtAllOfThemFinds(bool isTombEngine)
    {
        TexInfoLookupRules rules = isTombEngine ? TexInfoLookupRules.TombEngine : TexInfoLookupRules.Classic;
        var animations = new TextureAnimations(rules, 256, _sets, new TexInfoCounter());
        var random = new Random(7);
        int found = 0;

        for (int i = 0; i < 4000; i++)
        {
            bool isForTriangle = random.Next(3) == 0;
            var request = new TextureRequest(CreatePart(random), TextureDestination.RoomOrAggressive, isForTriangle);
            AnimatedTexturePart part = AnimatedTexturePart.Find(_sets, request.Area, isForTriangle, 5.0f)!.Value;

            TextureMatch? expected = animations.Shown.Where(shown => shown.ShowsPart && shown.Origin == part.Origin)
                .Select(shown => shown.Areas.FindNear(new TextureRequest(part.Shown, request.Destination, isForTriangle), AnimatedTexturePart.LookupMargin, false, false)).FirstOrDefault(static match => match is not null);

            int count = animations.Shown.Count;
            FaceTexture actual = animations.Find(request)!.Value;

            if (expected is { } match)
            {
                Assert.AreEqual(match.Child.TexInfoIndex, actual.TexInfoIndex, $"Part {i}");
                Assert.AreEqual(count, animations.Shown.Count);
                found++;
            }
            else
            {
                Assert.AreEqual(count + 1, animations.Shown.Count, $"Part {i}");
            }
        }

        Assert.IsTrue(found is > 500 and < 3500, $"{found} parts were there already.");
    }

    // The time for a face must not grow with the number of parts.
    [TestMethod]
    public void OfManyPartsOnlyThoseNearbyAreLookedAt()
    {
        var index = new AnimatedPartIndex();

        for (int x = 0; x < FrameSize; x++)
        {
            for (int y = 0; y < FrameSize; y++)
            {
                var animation = new TextureAnimation(_sets[0], new TextureAreaCollection(TexInfoLookupRules.Classic), showsPart: true);
                animation.AddFrames(PartAt(x, y).CutFrames(isForTriangle: false), TextureDestination.RoomOrAggressive, isForTriangle: false, maxJoinedSize: 256);
                index.Add(animation);
            }
        }

        TextureAnimation[] near = [.. index.FindNear(PartAt(20, 30), isForTriangle: false)];

        Assert.AreEqual(9, near.Length);
        CollectionAssert.AreEqual(new float[] { 19, 19, 19, 20, 20, 20, 21, 21, 21 }, near.Select(static animation => animation.Frames.First().GetRect().Start.X).ToArray());
        Assert.AreEqual(0, index.FindNear(PartAt(20, 30) with { Origin = _sets[1] }, isForTriangle: false).Count());

        AnimatedTexturePart PartAt(int x, int y)
            => new(_sets[0], _sets[0].Frames[0], Quad(new Rectangle2(x, y, x + 1.0f, y + 1.0f)));
    }

    // A part of the first or the second frame on a grid of four pixels, a little off, turned and with one of two blend modes.
    private TextureArea CreatePart(Random random)
    {
        float frame = random.Next(2) * FrameSize;
        Vector2 start = new(frame + (random.Next(15) * 4) + NextOffset(), (random.Next(15) * 4) + NextOffset());
        TextureArea part = Quad(new Rectangle2(start, start + new Vector2(4.0f)));

        part.ParentArea = new Rectangle2(frame, 0.0f, frame + FrameSize, FrameSize);
        part.BlendMode = random.Next(4) == 0 ? BlendMode.Additive : BlendMode.Normal;
        part.Rotate(random.Next(4));

        return part;

        float NextOffset()
            => random.Next(4) * 0.25f;
    }

    private AnimatedTextureSet CreateSet(params int[] frames)
    {
        var set = new AnimatedTextureSet();

        foreach (int frame in frames)
        {
            TextureArea area = Quad(new Rectangle2(frame * FrameSize, 0.0f, (frame + 1) * FrameSize, FrameSize));
            set.Frames.Add(new AnimatedTextureFrame { Texture = _texture, TexCoord0 = area.TexCoord0, TexCoord1 = area.TexCoord1, TexCoord2 = area.TexCoord2, TexCoord3 = area.TexCoord3, Repeat = 1 });
        }

        return set;
    }

    private TextureArea Quad(Rectangle2 area) => new()
    {
        Texture = _texture,
        TexCoord0 = new Vector2(area.X0, area.Y0),
        TexCoord1 = new Vector2(area.X1, area.Y0),
        TexCoord2 = new Vector2(area.X1, area.Y1),
        TexCoord3 = new Vector2(area.X0, area.Y1)
    };
}
