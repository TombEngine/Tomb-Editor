using System.Globalization;
using System.Text.RegularExpressions;
using TombEditor.Agent;
using TombEditor.Commands.LevelGuide;
using TombLib.AgentGuides;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Tests.Commands.LevelGuide;

/// <summary>
/// The level-building guide that the program carries: every limit it names is filled for every game version, the text follows the movement setting of a
/// level, every command it names is one an agent can reach, and each section reads on its own.
/// </summary>
[TestClass]
public class LevelBuildingGuideTests
{
    // A command named in the text, such as `build.door`.
    private static readonly Regex s_commandName = new(@"`(?<family>[a-zA-Z]+)\.(?<name>[a-z][a-z-]*)`", RegexOptions.CultureInvariant);

    [TestMethod]
    public void EveryLimitTheGuideNamesIsFilled_ForEveryGameVersion()
    {
        LevelBuildingGuide guide = LevelBuildingGuide.Embedded;

        foreach (TRVersion.Game game in Enum.GetValues<TRVersion.Game>())
        {
            string text = guide.Render(MovementProfile.Default.ForGame(game));

            Assert.IsFalse(text.Contains("{{", StringComparison.Ordinal), game + " leaves a limit unfilled.");
            Assert.IsTrue(text.Contains("384 units (1.5 clicks)", StringComparison.Ordinal), game + " has the step of the engines.");
        }
    }

    [TestMethod]
    public void TheGuideFollowsTheMovementSettingOfTheLevel()
    {
        MovementProfile changed = MovementProfile.Default with { Headroom = 1024, GrabGap = 3.2f };

        string text = LevelBuildingGuide.Embedded.Render(changed);
        string defaults = LevelBuildingGuide.Embedded.Render(MovementProfile.Default);

        StringAssert.Contains(text, "1024 units (4 clicks)");
        StringAssert.Contains(text, "3.2 sectors");
        Assert.IsFalse(defaults.Contains("3.2 sectors", StringComparison.Ordinal));
        StringAssert.Contains(defaults, "762 units (2.977 clicks)");
    }

    [TestMethod]
    public void AGameWithoutCrawlingReadsNoCrawlHeight()
    {
        string tr2 = LevelBuildingGuide.Embedded.Render(MovementProfile.Default.ForGame(TRVersion.Game.TR2));
        string tr4 = LevelBuildingGuide.Embedded.Render(MovementProfile.Default.ForGame(TRVersion.Game.TR4));

        StringAssert.Contains(tr2, "none (this level is judged without crawling)");
        Assert.IsFalse(tr4.Contains("none (this level", StringComparison.Ordinal));
        Assert.IsTrue(Count(tr4, "400 units") > Count(tr2, "400 units"), "The crawl height of the profile is a limit of TR4 and not of TR2.");
    }

    [TestMethod]
    public void EveryCommandTheGuideNamesIsOneAnAgentCanReach()
        => AssertNamesReachableCommands(LevelBuildingGuide.Embedded.Render(MovementProfile.Default), 20);

    [DataTestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TRNG)]
    public void EveryCommandThatAnEngineGuideNamesIsOneAnAgentCanReach(TRVersion.Game game)
        => AssertNamesReachableCommands(EngineGuide.Of(game)!.Whole, 2);

    [TestMethod]
    public void EveryCommandThatTheGuideOnScriptingNamesIsOneAnAgentCanReach()
        => AssertNamesReachableCommands(EngineGuide.OfScripting(TRVersion.Game.TRNG)!.Whole, 1);

    [TestMethod]
    public void EveryCommandThatADesignGuideNamesIsOneAnAgentCanReach()
    {
        foreach (DesignGuideInfo guide in DesignGuides.List)
            AssertNamesReachableCommands(DesignGuides.Find(guide.Id)!.Whole, 1);
    }

    private static void AssertNamesReachableCommands(string text, int least)
    {
        string[] reachable = [.. TombEditorAgentRules.CommandIds, .. TombEditorAgentRules.FullControlOnly];
        HashSet<string> families = [.. reachable.Select(static id => id[..id.IndexOf('.')])];
        int named = 0;

        foreach (Match match in s_commandName.Matches(text))
        {
            if (!families.Contains(match.Groups["family"].Value))
                continue;

            string id = match.Value.Trim('`');

            Assert.IsTrue(reachable.Contains(id), id + " is named by the guide but is not a command an agent can reach.");
            named++;
        }

        Assert.IsTrue(named > least, "The guide names the commands that build each part.");
    }

    [TestMethod]
    public void EverySectionReadsOnItsOwn_StartingWithItsHeading()
    {
        LevelBuildingGuide guide = LevelBuildingGuide.Embedded;

        CollectionAssert.AllItemsAreUnique(guide.Sections.Select(static section => section.Id).ToList());
        CollectionAssert.IsSubsetOf(new[] { "jumps", "water", "lighting", "doors-and-their-triggers" }, guide.Sections.Select(static section => section.Id).ToList());

        foreach (GuideSection section in guide.Sections)
        {
            string? text = guide.RenderSection(section.Id, MovementProfile.Default);

            Assert.IsNotNull(text, section.Id);
            Assert.IsTrue(text.StartsWith("## " + section.Title + "\n", StringComparison.Ordinal), section.Id + " starts with its heading.");
            Assert.AreEqual(1, text.Split('\n').Count(static line => line.StartsWith("## ", StringComparison.Ordinal)), section.Id + " holds no other section.");
        }

        Assert.IsNull(guide.RenderSection("no-such-section", MovementProfile.Default));
    }

    [TestMethod]
    public void TheTablesOfTheJumpsHoldTheMeasuredNumbers()
    {
        string text = LevelBuildingGuide.Embedded.Render(MovementProfile.Default);

        StringAssert.Contains(text, $"| Jump up | {Height(LaraJump.Up.Rise)} | {Height(LaraJump.Up.ClearCeiling)} |");
        StringAssert.Contains(text, $"| Running jump | {Height(LaraJump.Running.Rise)} | {Height(LaraJump.Running.ClearCeiling)} |");
        StringAssert.Contains(text, $"| Standing jump forward | {Height(LaraJump.Standing.Rise)} | {Height(LaraJump.Standing.ClearCeiling)} |");

        (string Target, int Clicks)[] targets =
        [
            ("4 clicks lower", -4), ("2 clicks lower", -2), ("1 click lower", -1), ("the same height", 0), ("1 click higher", 1), ("2 clicks higher", 2), ("3 clicks higher", 3),
            ("4 clicks higher", 4), ("5 clicks higher", 5), ("6 clicks higher", 6)
        ];

        foreach ((string target, int clicks) in targets)
            StringAssert.Contains(text, $"| {target} | {Gaps(clicks, null)} |");

        foreach (int ceiling in new[] { 6, 5, 4 })
            StringAssert.Contains(text, $"| {ceiling} clicks | {Gaps(0, ceiling)} |");
    }

    [TestMethod]
    public void ALimitTheGuideDoesNotKnowIsAnError()
    {
        Assert.ThrowsException<FormatException>(() => new LevelBuildingGuide("Lara jumps {{jumpHeight}}.").Render(MovementProfile.Default));
        Assert.ThrowsException<FormatException>(() => new LevelBuildingGuide("A gap of {{grabGap:clicksUp}}.").Render(MovementProfile.Default));
    }

    private static string Height(int units)
        => string.Create(CultureInfo.InvariantCulture, $"{units} units ({units / (double)Level.FullClickHeight:0.#} clicks)");

    // A row of the guide: what a running and a standing jump land and grab, rounded down.
    private static string Gaps(int targetClicks, int? ceilingClicks)
    {
        IEnumerable<string> cells =
            from jump in new[] { LaraJump.Running, LaraJump.Standing }
            from grab in new[] { false, true }
            select jump.LongestGap(targetClicks * Level.FullClickHeight, grab, ceilingClicks * Level.FullClickHeight) is { } gap
                ? (MathF.Floor(gap * 100.0f) / 100.0f).ToString("0.00", CultureInfo.InvariantCulture)
                : "-";

        return string.Join(" | ", cells);
    }

    private static int Count(string text, string part)
        => Regex.Matches(text, Regex.Escape(part)).Count;
}
