using System.Text.RegularExpressions;
using TombEditor.Agent;
using TombEditor.Commands;
using TombEditor.Commands.LevelGuide;
using TombLib.AgentGuides;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.Tests.Commands.LevelGuide;

/// <summary>
/// The guide on triggers: every engine reads only what counts for it, with a row for each trigger type and target type that it has, and the sections and commands that the guide names are there.
/// </summary>
[TestClass]
public sealed class TriggerGuideTests
{
    // More than this is no longer read whole before the first trigger.
    private const int LongestGuide = 24_000;

    private static readonly Regex s_commandName = new(@"`(?<family>[a-zA-Z]+)\.(?<name>[a-z][a-z-]*)`", RegexOptions.CultureInvariant);

    private static readonly Regex s_pointer = new(@"\((?<guide>guide|engine): (?<section>[a-z0-9-]+)\)", RegexOptions.CultureInvariant);

    private static readonly TRVersion.Game[] s_games = Enum.GetValues<TRVersion.Game>();

    [TestMethod]
    public void EveryEngineReadsAGuideWithoutTheNamesOfEngines()
    {
        foreach (TRVersion.Game game in s_games)
        {
            GuideText guide = TriggerGuide.Embedded.Of(game);

            StringAssert.StartsWith(guide.Whole, "# Triggers and currents\n");
            Assert.IsFalse(Regex.IsMatch(guide.Whole, @"^(#+|-|\|) \[", RegexOptions.Multiline), game + " reads the engines of an entry.");
            Assert.IsTrue(guide.Whole.Length <= LongestGuide, $"{game} reads {guide.Whole.Length} characters.");
            CollectionAssert.AllItemsAreUnique(guide.Sections.Select(static section => section.Id).ToList());
            CollectionAssert.IsSubsetOf(new[] { "several-triggers-on-one-sector", "code-bits", "recipes", "currents-sinks" }, guide.Sections.Select(static section => section.Id).ToList());
        }
    }

    [TestMethod]
    public void NoEngineReadsWhatOnlyAnotherOneHas()
    {
        string tombEngine = TriggerGuide.Embedded.Of(TRVersion.Game.TombEngine).Whole;
        string trng = TriggerGuide.Embedded.Of(TRVersion.Game.TRNG).Whole;

        foreach (string word in new[] { "TRNG", "TRX", "conditionNg", "plugin" })
            Assert.IsFalse(tombEngine.Contains(word, StringComparison.OrdinalIgnoreCase), word);

        foreach (string word in new[] { "TombEngine", "TRX", "volume" })
            Assert.IsFalse(trng.Contains(word, StringComparison.OrdinalIgnoreCase), word);
    }

    [TestMethod]
    public void EveryTriggerTypeAndTargetTypeOfAnEngineIsInATableAndNoOther()
    {
        foreach (TRVersion.Game game in s_games)
        {
            TriggerRules rules = EngineSpec.Of(game).Triggers;
            GuideText guide = TriggerGuide.Embedded.Of(game);
            HashSet<string> types = RowsOf(guide, "the-common-types", "rare-types");
            HashSet<string> targetTypes = RowsOf(guide, "what-a-trigger-acts-on");

            // Conditions have a target type of their own, which the engine lists nowhere else.
            IEnumerable<TriggerTargetType> expected = rules.Types.Contains(TriggerType.ConditionNg) ? rules.TargetTypes.Append(TriggerTargetType.ParameterNg).Distinct() : rules.TargetTypes;

            CollectionAssert.AreEquivalent(rules.Types.Select(static type => EnumNames.Of(type)).ToList(), types.ToList(), game + ": the trigger types.");
            CollectionAssert.AreEquivalent(expected.Select(static type => EnumNames.Of(type)).ToList(), targetTypes.ToList(), game + ": the target types.");
        }
    }

    [TestMethod]
    public void TheSectionsAndCommandsThatTheGuideNamesAreThere()
    {
        string[] building = [.. LevelBuildingGuide.Embedded.Sections.Select(static section => section.Id)];
        string[] reachable = [.. TombEditorAgentRules.CommandIds, .. TombEditorAgentRules.FullControlOnly];
        HashSet<string> families = [.. reachable.Select(static id => id[..id.IndexOf('.')])];

        foreach (TRVersion.Game game in s_games)
        {
            string text = TriggerGuide.Embedded.Of(game).Whole;
            string[] engine = [.. EngineGuide.Of(game)?.Sections.Select(static section => section.Id) ?? []];

            foreach (Match pointer in s_pointer.Matches(text))
                CollectionAssert.Contains(pointer.Groups["guide"].Value == "guide" ? building : engine, pointer.Groups["section"].Value, $"{game}: {pointer.Value} is no section.");

            foreach (Match command in s_commandName.Matches(text).Where(match => families.Contains(match.Groups["family"].Value)))
                CollectionAssert.Contains(reachable, command.Value.Trim('`'));
        }
    }

    [TestMethod]
    public void AMarkCountsForAnItemARowAndAHeadingWithAllBelowIt()
    {
        var text = new EngineMarkedText("# Head\n\n## One\n\n| A | B |\n|---|---|\n| [TRX] x | 1 |\n| y | 2 |\n\n## [TRNG] Two\n\nWords.\n\n### Part\n\n- An item,\n  in two lines.\n\n## Three\n\n### [TR4] Four\n\n- [TR5] Never.\n\n### Five\n\nEnd.\n");

        Assert.AreEqual("# Head\n\n## One\n\n| A | B |\n|---|---|\n| y | 2 |\n\n## Three\n\n### Five\n\nEnd.\n", text.Of(TRVersion.Game.TR5).Whole);
        Assert.AreEqual("# Head\n\n## One\n\n| A | B |\n|---|---|\n| x | 1 |\n| y | 2 |\n\n## Three\n\n### Five\n\nEnd.\n", text.Of(TRVersion.Game.TR1X).Whole);
        Assert.AreEqual("# Head\n\n## One\n\n| A | B |\n|---|---|\n| y | 2 |\n\n## Three\n\n### Four\n\n### Five\n\nEnd.\n", text.Of(TRVersion.Game.TR4).Whole);
        CollectionAssert.AreEqual(new[] { "one", "two", "three" }, text.Of(TRVersion.Game.TRNGCE).Sections.Select(static section => section.Id).ToArray());
        StringAssert.Contains(text.Of(TRVersion.Game.TRNGCE).FindSection("two")!, "### Part\n\n- An item,\n  in two lines.\n");
    }

    // The names in the first cell of the rows of the tables of some sections.
    private static HashSet<string> RowsOf(GuideText guide, params string[] sections)
    {
        return [.. sections.SelectMany(id => (guide.FindSection(id) ?? string.Empty).Split('\n'))
            .Where(static line => line.StartsWith("| `", StringComparison.Ordinal))
            .SelectMany(static line => Regex.Matches(line.Split('|')[1], "`(?<name>[^`]+)`"))
            .Select(static match => match.Groups["name"].Value)];
    }
}
