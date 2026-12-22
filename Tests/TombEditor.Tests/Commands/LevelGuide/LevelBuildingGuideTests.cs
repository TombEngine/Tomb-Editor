using System.Text.RegularExpressions;
using TombEditor.Agent;
using TombEditor.Commands.LevelGuide;
using TombLib.LevelData;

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

        StringAssert.Contains(tr2, "none (this engine has no crawling)");
        Assert.IsFalse(tr4.Contains("no crawling", StringComparison.Ordinal));
        Assert.IsTrue(Count(tr4, "400 units") > Count(tr2, "400 units"), "The crawl height of the profile is a limit of TR4 and not of TR2.");
    }

    [TestMethod]
    public void EveryCommandTheGuideNamesIsOneAnAgentCanReach()
    {
        string[] reachable = [.. TombEditorAgentRules.CommandIds, .. TombEditorAgentRules.FullControlOnly];
        HashSet<string> families = [.. reachable.Select(static id => id[..id.IndexOf('.')])];
        string text = LevelBuildingGuide.Embedded.Render(MovementProfile.Default);
        int named = 0;

        foreach (Match match in s_commandName.Matches(text))
        {
            if (!families.Contains(match.Groups["family"].Value))
                continue;

            string id = match.Value.Trim('`');

            Assert.IsTrue(reachable.Contains(id), id + " is named by the guide but is not a command an agent can reach.");
            named++;
        }

        Assert.IsTrue(named > 20, "The guide names the commands that build each part.");
    }

    [TestMethod]
    public void EverySectionReadsOnItsOwn_StartingWithItsHeading()
    {
        LevelBuildingGuide guide = LevelBuildingGuide.Embedded;

        CollectionAssert.AllItemsAreUnique(guide.Sections.Select(static section => section.Id).ToList());
        CollectionAssert.IsSubsetOf(new[] { "jumps", "water", "lighting", "doors-and-their-triggers" }, guide.Sections.Select(static section => section.Id).ToList());

        foreach (LevelGuideSection section in guide.Sections)
        {
            string? text = guide.RenderSection(section.Id, MovementProfile.Default);

            Assert.IsNotNull(text, section.Id);
            Assert.IsTrue(text.StartsWith("## " + section.Title + "\n", StringComparison.Ordinal), section.Id + " starts with its heading.");
            Assert.AreEqual(1, text.Split('\n').Count(static line => line.StartsWith("## ", StringComparison.Ordinal)), section.Id + " holds no other section.");
        }

        Assert.IsNull(guide.RenderSection("no-such-section", MovementProfile.Default));
    }

    [TestMethod]
    public void ALimitTheGuideDoesNotKnowIsAnError()
    {
        Assert.ThrowsException<FormatException>(() => new LevelBuildingGuide("Lara jumps {{jumpHeight}}.").Render(MovementProfile.Default));
        Assert.ThrowsException<FormatException>(() => new LevelBuildingGuide("A gap of {{grabGap:clicksUp}}.").Render(MovementProfile.Default));
    }

    private static int Count(string text, string part)
        => Regex.Matches(text, Regex.Escape(part)).Count;
}
