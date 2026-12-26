using Nickelony.Toolkit.Commands;
using System.Text.RegularExpressions;
using TombEditor.Agent;
using TombEditor.Commands;
using TombEditor.Commands.LevelGuide;
using TombLib.AgentGuides;
using TombLib.LevelData;

namespace TombEditor.Tests.Commands.LevelGuide;

/// <summary>
/// The guide on triggers: an agent reads it whole or one section at a time, it tells of every trigger type and target type that the editor has, and the sections and commands it names are there.
/// </summary>
[TestClass]
public sealed class TriggerGuideTests
{
    // More than this is no longer read whole before the first trigger.
    private const int LongestGuide = 26_000;

    private static readonly Regex s_commandName = new(@"`(?<family>[a-zA-Z]+)\.(?<name>[a-z][a-z-]*)`", RegexOptions.CultureInvariant);

    private static readonly Regex s_pointer = new(@"\((?<guide>guide|engine): (?<section>[a-z0-9-]+)\)", RegexOptions.CultureInvariant);

    // The answers depend on no level, so there is no editor to give.
    private static readonly LevelGuideServices s_services = new(null!);

    [TestMethod]
    public void TheGuideReadsWhole_OrOneSectionAtATime()
    {
        TriggerGuideAnswer whole = s_services.ReadTriggers(new LevelGuideArguments());

        StringAssert.StartsWith(whole.Text, "# Triggers, volumes and currents\n");
        Assert.IsNull(whole.Section);
        Assert.IsTrue(whole.Text.Length <= LongestGuide, $"The guide has {whole.Text.Length} characters.");
        CollectionAssert.AllItemsAreUnique(whole.Sections.Select(static section => section.Id).ToList());

        foreach (GuideSection section in whole.Sections)
            StringAssert.StartsWith(s_services.ReadTriggers(new LevelGuideArguments(section.Id)).Text, "## " + section.Title + "\n");

        string refusal = Assert.ThrowsException<CommandInvalidArgumentsException>(static () => s_services.ReadTriggers(new LevelGuideArguments("no-such-section"))).Message;

        StringAssert.Contains(refusal, "recipes");
    }

    [TestMethod]
    public void EveryTriggerTypeAndTargetTypeIsInATable()
    {
        string[] rows = [.. TriggerGuide.Embedded.Whole.Split('\n').Where(static line => line.StartsWith("| `", StringComparison.Ordinal)).Select(static line => line.Split('|')[1])];

        foreach (string name in Enum.GetValues<TriggerType>().Select(static type => EnumNames.Of(type)).Concat(Enum.GetValues<TriggerTargetType>().Select(static type => EnumNames.Of(type))))
            Assert.IsTrue(rows.Any(row => row.Contains($"`{name}`", StringComparison.Ordinal)), name + " has no row in the guide.");
    }

    [TestMethod]
    public void TheSectionsAndCommandsThatTheGuideNamesAreThere()
    {
        string text = TriggerGuide.Embedded.Whole;
        string[] building = [.. LevelBuildingGuide.Embedded.Sections.Select(static section => section.Id)];
        string[] engine = [.. Enum.GetValues<TRVersion.Game>().SelectMany(static game => EngineGuide.Of(game)?.Sections.Select(static section => section.Id) ?? [])];
        string[] reachable = [.. TombEditorAgentRules.CommandIds, .. TombEditorAgentRules.FullControlOnly];
        HashSet<string> families = [.. reachable.Select(static id => id[..id.IndexOf('.')])];

        foreach (Match pointer in s_pointer.Matches(text))
            CollectionAssert.Contains(pointer.Groups["guide"].Value == "guide" ? building : engine, pointer.Groups["section"].Value);

        foreach (Match command in s_commandName.Matches(text).Where(match => families.Contains(match.Groups["family"].Value)))
            CollectionAssert.Contains(reachable, command.Value.Trim('`'));
    }
}
