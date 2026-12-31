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
    public void EveryEngineNameReadsTheGuideOfThatEngine_FromAnyLevel()
    {
        foreach (TRVersion.Game game in Enum.GetValues<TRVersion.Game>())
        {
            foreach (string name in new[] { game.ToString(), game.ToString().ToLowerInvariant() })
            {
                EngineGuideAnswer answer = EngineGuideAnswer.Of(TRVersion.Game.TR4, null, name);

                Assert.AreEqual(game, answer.Engine, name);
                Assert.AreEqual(EngineGuide.Of(game)?.Whole, answer.Text, name);
            }
        }

        Assert.AreEqual(TRVersion.Game.TombEngine, EngineGuideAnswer.Of(TRVersion.Game.TRNG, null, "ten").Engine, "TombIDE calls TombEngine ten.");
    }

    [DataTestMethod]
    [DataRow("TR9")]
    [DataRow("16")]
    [DataRow("")]
    public void AnUnknownEngineIsRefusedWithTheListOfTheEngines(string name)
    {
        ArgumentException exception = Assert.ThrowsException<ArgumentException>(() => EngineGuideAnswer.Of(TRVersion.Game.TRNG, null, name));

        foreach (string known in Enum.GetNames<TRVersion.Game>())
            StringAssert.Contains(exception.Message, known);
    }

    [DataTestMethod]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TRNGCE)]
    public void TheFirstPartOfTheGuideOnTrngNamesTheSecond(TRVersion.Game game)
    {
        EngineGuideAnswer first = EngineGuideAnswer.Of(game, null);
        EngineGuideAnswer second = EngineGuideAnswer.Of(game, null, scripting: true);

        Assert.IsFalse(first.Scripting);
        StringAssert.Contains(first.More, "scripting true");
        Assert.IsTrue(second.Scripting);
        Assert.IsNull(second.More);
        Assert.AreEqual(game, second.Engine);
        StringAssert.StartsWith(second.Text, "# TRNG: scripting in depth\n");
    }

    [TestMethod]
    public void EverySectionOfTheSecondPartReadsOnItsOwn()
    {
        GuideText guide = EngineGuide.OfScripting(TRVersion.Game.TRNG)!;
        List<string> ids = [.. guide.Sections.Select(static section => section.Id)];

        CollectionAssert.AllItemsAreUnique(ids);
        CollectionAssert.IsSubsetOf(new[] { "triggergroup-in-depth", "globaltrigger-in-depth", "parameters", "customize", "what-goes-wrong-most-often" }, ids);

        foreach (GuideSection section in guide.Sections)
            StringAssert.StartsWith(EngineGuideAnswer.Of(TRVersion.Game.TRNG, section.Id, scripting: true).Text, "## " + section.Title + "\n");

        Assert.ThrowsException<ArgumentException>(static () => EngineGuideAnswer.Of(TRVersion.Game.TRNG, "common-practice", scripting: true));
    }

    [TestMethod]
    public void AGuideWithoutASecondPartNamesNoneAndRefusesIt()
    {
        Assert.IsNull(EngineGuideAnswer.Of(TRVersion.Game.TombEngine, null).More);

        ArgumentException exception = Assert.ThrowsException<ArgumentException>(static () => EngineGuideAnswer.Of(TRVersion.Game.TombEngine, null, scripting: true));

        StringAssert.Contains(exception.Message, "no second part");
        Assert.IsFalse(EngineGuideAnswer.Of(TRVersion.Game.TR4, null, scripting: true).HasGuide);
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
