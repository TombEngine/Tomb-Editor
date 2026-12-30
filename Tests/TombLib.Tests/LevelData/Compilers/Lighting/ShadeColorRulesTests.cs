using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Lighting;

namespace TombLib.Tests.LevelData.Compilers.Lighting;

/// <summary>The light of a vertex color and back: a corner between two ends with the same color must have exactly this color.</summary>
[TestClass]
public class ShadeColorRulesTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    public void EveryGrayGivesItselfBack(TRVersion.Game version)
    {
        var rules = ClassicShadeColorRules.For(new LevelSettings { GameVersion = version });

        for (uint color = 0; color <= 255 << 5; color++)
            Assert.AreEqual(color, rules.FromLight(rules.ToLight(color)));

        Assert.AreEqual(0u, rules.FromLight(new Vector3(5.0f)), "The brightest one");
        Assert.AreEqual(255u << 5, rules.FromLight(new Vector3(-1.0f)), "The darkest one");
    }

    [TestMethod]
    public void EveryColorOfALightWordGivesItselfBack()
    {
        var rules = ClassicShadeColorRules.For(new LevelSettings { GameVersion = TRVersion.Game.TR4 });

        for (uint color = 0; color < 1 << 15; color++)
            Assert.AreEqual(color, rules.FromLight(rules.ToLight(color)));

        Assert.AreEqual(0x7C10u, rules.FromLight(new Vector3(5.0f, -1.0f, 1.0f)));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR5, false)]
    [DataRow(TRVersion.Game.TRNG, true)]
    public void EveryPartOfAFullColorGivesItselfBack(TRVersion.Game version, bool has32BitLighting)
    {
        var rules = ClassicShadeColorRules.For(new LevelSettings { GameVersion = version, Room32BitLighting = has32BitLighting });

        for (uint part = 0; part < 256; part++)
        {
            uint color = 0xFF000000 | (part << 16) | ((255 - part) << 8) | (part ^ 0x55);
            Assert.AreEqual(color, rules.FromLight(rules.ToLight(color)));
        }
    }

    [TestMethod]
    public void TombEngineKeepsTheWholeColor()
    {
        var color = new Vector3(0.1f, 0.7f, 3.0f);

        Assert.AreEqual(color, TombEngineShadeColorRules.Instance.FromLight(TombEngineShadeColorRules.Instance.ToLight(color)));
    }
}
