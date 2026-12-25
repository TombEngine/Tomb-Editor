using TombLib.AgentGuides;
using TombLib.LevelData;

namespace TombLib.Data.Tests.AgentGuides;

/// <summary>The guides on the engines that the library carries: which engine gets which one, how a section reads on its own, and what an engine without a guide answers.</summary>
[TestClass]
public class EngineGuideTests
{
    [DataTestMethod]
    [DataRow(TRVersion.Game.TombEngine, "# TombEngine")]
    [DataRow(TRVersion.Game.TR1X, "# TRX")]
    [DataRow(TRVersion.Game.TR2X, "# TRX")]
    [DataRow(TRVersion.Game.TR3X, "# TRX")]
    [DataRow(TRVersion.Game.TRNG, "# TRNG")]
    [DataRow(TRVersion.Game.TRNGCE, "# TRNG")]
    public void AnEngineGetsItsOwnGuide(TRVersion.Game game, string start)
    {
        EngineGuideAnswer answer = EngineGuideAnswer.Of(game, null);

        Assert.IsTrue(answer.HasGuide);
        Assert.AreEqual(game, answer.Engine);
        Assert.IsNull(answer.Section);
        StringAssert.StartsWith(answer.Text, start);
        Assert.AreEqual("Common practice", answer.Sections[^1].Title, "The suggestions stand apart from the facts, at the end.");
    }

    [DataTestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    public void AnOriginalGameHasNoGuide(TRVersion.Game game)
    {
        EngineGuideAnswer answer = EngineGuideAnswer.Of(game, "common-practice");

        Assert.IsFalse(answer.HasGuide);
        Assert.IsNull(answer.Text);
        Assert.AreEqual(0, answer.Sections.Count);
    }

    [DataTestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TRNG)]
    public void EverySectionReadsOnItsOwn(TRVersion.Game game)
    {
        GuideText guide = EngineGuide.Of(game)!;

        CollectionAssert.AllItemsAreUnique(guide.Sections.Select(static section => section.Id).ToList());

        foreach (GuideSection section in guide.Sections)
        {
            string text = EngineGuideAnswer.Of(game, section.Id).Text!;

            StringAssert.StartsWith(text, "## " + section.Title + "\n");
            Assert.AreEqual(1, text.Split('\n').Count(static line => line.StartsWith("## ", StringComparison.Ordinal)), section.Id + " holds no other section.");
        }
    }

    [TestMethod]
    public void AMissingSectionNamesThoseThatExist()
    {
        ArgumentException exception = Assert.ThrowsException<ArgumentException>(static () => EngineGuideAnswer.Of(TRVersion.Game.TRNG, "lua"));

        StringAssert.Contains(exception.Message, "no section lua");
        StringAssert.Contains(exception.Message, "common-practice");
    }

    [TestMethod]
    public void TheSectionsOfATextAreItsSecondLevelHeadings()
    {
        var guide = new GuideText("# Title\r\nIntro\r\n## One: two\r\na\r\n### Part\r\n## Last\r\nb");

        CollectionAssert.AreEqual(new[] { new GuideSection("one-two", "One: two"), new GuideSection("last", "Last") }, guide.Sections.ToArray());
        Assert.AreEqual("## One: two\na\n### Part\n", guide.FindSection("one-two"));
        Assert.AreEqual("## Last\nb\n", guide.FindSection("last"));
        Assert.IsNull(guide.FindSection("part"));
    }
}
