using System.Text.RegularExpressions;
using TombEditor.Agent;
using TombEditor.Commands.LevelGuide;
using TombLib.AgentGuides;
using TombLib.LevelData;

namespace TombEditor.Tests.Commands.LevelGuide;

/// <summary>
/// The toolbox that the program carries: every engine reads only what counts for it, every place in the guides that an entry points to is there for that engine, every command it names
/// is one an agent can reach, and it stays short enough to be read before the work starts.
/// </summary>
[TestClass]
public class LevelToolboxTests
{
    // More than this is no longer read whole before the work starts.
    private const int LongestToolbox = 20_000;

    // A command named in the text, such as `build.door`.
    private static readonly Regex s_commandName = new(@"`(?<family>[a-zA-Z]+)\.(?<name>[a-z][a-z-]*)`", RegexOptions.CultureInvariant);

    // A place in a guide, such as (guide: jumps) or (engine: objects).
    private static readonly Regex s_pointer = new(@"\b(?<guide>guide|engine):\s+(?<section>[a-z0-9-]+)", RegexOptions.CultureInvariant);

    private static readonly TRVersion.Game[] s_games = Enum.GetValues<TRVersion.Game>();

    [TestMethod]
    public void EveryEngineReadsAToolboxWithoutTheNamesOfEngines()
    {
        foreach (TRVersion.Game game in s_games)
        {
            GuideText toolbox = LevelToolbox.Embedded.Of(game);

            Assert.IsFalse(toolbox.Whole.Contains("- [", StringComparison.Ordinal), game + " reads the engines of an entry.");
            Assert.IsTrue(toolbox.Whole.Length <= LongestToolbox, $"{game} reads {toolbox.Whole.Length} characters.");
            CollectionAssert.IsSubsetOf(new[] { "making-something-happen", "something-to-stand-on", "cameras", "shape" }, toolbox.Sections.Select(static section => section.Id).ToList());
        }
    }

    [TestMethod]
    public void EveryGroupHasEntriesForEveryEngine()
    {
        foreach (TRVersion.Game game in s_games)
        {
            GuideText toolbox = LevelToolbox.Embedded.Of(game);

            foreach (GuideSection section in toolbox.Sections)
            {
                string text = toolbox.FindSection(section.Id) ?? string.Empty;

                Assert.IsTrue(text.Split('\n').Count(static line => line.StartsWith("- ", StringComparison.Ordinal)) >= 2, $"{game}: {section.Id} has no entries.");
            }
        }
    }

    [TestMethod]
    public void EveryPlaceThatAnEntryPointsToIsThereForItsEngine()
    {
        IReadOnlyList<string> building = [.. LevelBuildingGuide.Embedded.Sections.Select(static section => section.Id)];

        foreach (TRVersion.Game game in s_games)
        {
            IReadOnlyList<string> engine = [.. EngineGuide.Of(game)?.Sections.Select(static section => section.Id) ?? []];

            // The head explains the form with two examples.
            foreach (string text in GroupsOf(game))
            {
                foreach (Match pointer in s_pointer.Matches(text))
                {
                    string id = pointer.Groups["section"].Value;

                    Assert.IsTrue((pointer.Groups["guide"].Value == "guide" ? building : engine).Contains(id), $"{game}: {pointer.Value} is no section.");
                }
            }
        }
    }

    [TestMethod]
    public void EveryCommandTheToolboxNamesIsOneAnAgentCanReach()
    {
        string[] reachable = [.. TombEditorAgentRules.CommandIds, .. TombEditorAgentRules.FullControlOnly];
        HashSet<string> families = [.. reachable.Select(static id => id[..id.IndexOf('.')])];
        int named = 0;

        foreach (Match match in s_games.SelectMany(static game => s_commandName.Matches(LevelToolbox.Embedded.Of(game).Whole)))
        {
            if (!families.Contains(match.Groups["family"].Value))
                continue;

            string id = match.Value.Trim('`');

            Assert.IsTrue(reachable.Contains(id), id + " is named by the toolbox but is not a command an agent can reach.");
            named++;
        }

        Assert.IsTrue(named > 50 * s_games.Length, "The toolbox names the commands for each wish.");
    }

    [TestMethod]
    public void AnEntryCountsForTheEnginesItNames()
    {
        var toolbox = new LevelToolbox("# Head\n\n## Group\n\n- For all,\n  in two lines.\n- [TRX, TR4] For some,\n  in two lines.\n- [TRNG] For one.\n\nA last line.\n");

        Assert.AreEqual("# Head\n\n## Group\n\n- For all,\n  in two lines.\n- For some,\n  in two lines.\n\nA last line.\n", toolbox.Of(TRVersion.Game.TR2X).Whole);
        Assert.AreEqual(toolbox.Of(TRVersion.Game.TR4).Whole, toolbox.Of(TRVersion.Game.TR3X).Whole);
        Assert.AreEqual("# Head\n\n## Group\n\n- For all,\n  in two lines.\n- For one.\n\nA last line.\n", toolbox.Of(TRVersion.Game.TRNGCE).Whole);
        Assert.AreEqual("# Head\n\n## Group\n\n- For all,\n  in two lines.\n\nA last line.\n", toolbox.Of(TRVersion.Game.TombEngine).Whole);
        Assert.ThrowsException<FormatException>(() => new LevelToolbox("- [TR9] A wish.").Of(TRVersion.Game.TR4));
    }

    [TestMethod]
    public void WhatHoldsLaraIsSaidForEachEngine()
    {
        string tombEngine = LevelToolbox.Embedded.Of(TRVersion.Game.TombEngine).FindSection("something-to-stand-on")!;
        string trng = LevelToolbox.Embedded.Of(TRVersion.Game.TRNG).FindSection("something-to-stand-on")!;

        StringAssert.Contains(tombEngine, "are floors by themselves");
        Assert.IsFalse(tombEngine.Contains("only where a trigger", StringComparison.Ordinal));
        StringAssert.Contains(trng, "only where a trigger");
        Assert.IsFalse(trng.Contains("are floors by themselves", StringComparison.Ordinal));
    }

    [TestMethod]
    public void TheInstructionsNameTheToolboxBeforeEveryGuide()
    {
        int toolbox = TombEditorAgentDefinition.Instructions.IndexOf(LevelGuideCommandIds.ReadToolbox, StringComparison.Ordinal);

        Assert.IsTrue(toolbox >= 0);

        foreach (string id in new[] { LevelGuideCommandIds.Read, LevelGuideCommandIds.ReadEngine, LevelGuideCommandIds.ReadTriggers, LevelGuideCommandIds.ReadDesign })
            Assert.IsTrue(TombEditorAgentDefinition.Instructions.IndexOf(id, StringComparison.Ordinal) > toolbox, id + " comes after the toolbox.");
    }

    private static IEnumerable<string> GroupsOf(TRVersion.Game game)
    {
        GuideText toolbox = LevelToolbox.Embedded.Of(game);

        return toolbox.Sections.Select(section => toolbox.FindSection(section.Id)!);
    }
}
