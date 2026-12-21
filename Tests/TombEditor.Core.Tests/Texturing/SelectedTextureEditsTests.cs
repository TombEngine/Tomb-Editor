using System.Numerics;
using TombEditor.Texturing;
using TombLib.Utils;

namespace TombEditor.Tests.Texturing;

/// <summary>
/// The edits of the selected texture that the keys make: the blend mode key visits the six modes of its cycle and comes back, a mode outside the cycle stays, mirroring twice gives the
/// texture back, and no edit touches what it does not name.
/// </summary>
[TestClass]
public sealed class SelectedTextureEditsTests
{
    private static readonly BlendMode[] s_cycle = [BlendMode.Normal, BlendMode.Additive, BlendMode.Subtract, BlendMode.Exclude, BlendMode.Screen, BlendMode.Lighten];

    [TestMethod]
    public void TheBlendModeKeyVisitsEveryModeOfItsCycleOnceAndComesBackToNormal()
    {
        var visited = new List<BlendMode>();
        BlendMode mode = BlendMode.Normal;

        do
        {
            visited.Add(mode);
            mode = SelectedTextureEdits.NextBlendMode(mode);
        }
        while (mode != BlendMode.Normal && visited.Count <= s_cycle.Length);

        CollectionAssert.AreEqual(s_cycle, visited);
    }

    [TestMethod]
    public void AModeOutsideTheCycleStays()
    {
        foreach (BlendMode mode in Enum.GetValues<BlendMode>().Except(s_cycle))
            Assert.AreEqual(mode, SelectedTextureEdits.NextBlendMode(mode), mode.ToString());
    }

    [TestMethod]
    public void MirroringTwiceGivesTheTextureBack_AndKeepsItsAttributes()
    {
        TextureArea texture = Sample();
        TextureArea mirrored = SelectedTextureEdits.Mirror(texture);

        Assert.AreEqual((texture.TexCoord3, texture.TexCoord2, texture.TexCoord1, texture.TexCoord0), (mirrored.TexCoord0, mirrored.TexCoord1, mirrored.TexCoord2, mirrored.TexCoord3));
        Assert.AreEqual((texture.BlendMode, texture.DoubleSided), (mirrored.BlendMode, mirrored.DoubleSided));
        Assert.AreEqual(texture, SelectedTextureEdits.Mirror(mirrored));
    }

    [TestMethod]
    public void FourQuarterTurnsGiveAQuadBack_AndTheAttributeEditsChangeOnlyTheirAttribute()
    {
        TextureArea texture = Sample();
        TextureArea turned = texture;

        for (int i = 0; i < 4; i++)
            turned = SelectedTextureEdits.Rotate(turned);

        Assert.AreEqual(texture, turned);
        Assert.AreNotEqual(texture, SelectedTextureEdits.Rotate(texture));

        TextureArea doubleSided = SelectedTextureEdits.ToggleDoubleSided(texture);
        TextureArea screen = SelectedTextureEdits.WithBlendMode(texture, BlendMode.Screen);

        Assert.AreEqual(!texture.DoubleSided, doubleSided.DoubleSided);
        Assert.AreEqual(texture, SelectedTextureEdits.ToggleDoubleSided(doubleSided));
        Assert.AreEqual(BlendMode.Screen, screen.BlendMode);
        Assert.AreEqual(texture, SelectedTextureEdits.WithBlendMode(screen, texture.BlendMode));
    }

    private static TextureArea Sample()
        => new()
        {
            TexCoord0 = new Vector2(0.0f, 64.0f),
            TexCoord1 = new Vector2(0.0f, 0.0f),
            TexCoord2 = new Vector2(64.0f, 0.0f),
            TexCoord3 = new Vector2(64.0f, 64.0f),
            BlendMode = BlendMode.Additive,
            DoubleSided = true
        };
}
