#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.AgentGuides;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.LevelGuide;

/// <summary>
/// The level guide command group: the Query <c>rules.toolbox</c>, which answers what to take for which wish, the Query <c>rules.engine-guide</c>, which answers what the engine of the level can do, the Query <c>rules.trigger-guide</c>, which answers how triggers and currents work in the engine of the level, the Query <c>rules.design-guide</c>, which answers how the levels of a game are designed, the Query <c>rules.play-guide</c>, which answers how to play a level on the side, and the Query <c>rules.guide</c>, which answers the guide for agents on building spaces that Lara can use and on lighting them
/// (<see cref="ILevelGuideServices"/>). It sits in the Rules category of the palette, beside the movement limits that it fills in. The group claims no interactive command.
/// </summary>
/// <remarks>
/// The guides are served as commands because the MCP layer of the bridge serves tools only; the texts live in <c>docs/level-toolbox.md</c>, <c>docs/level-building-guide.md</c>, <c>docs/engine-guides</c>, <c>docs/trigger-guide.md</c>, <c>docs/design-guides</c> and <c>docs/play-test-guide.md</c>.
/// </remarks>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The core, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class LevelGuideCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<ILevelGuideServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "level-guide";

    /// <inheritdoc />
    protected override string CategoryKey => "LevelGuide.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<ToolboxArguments, ToolboxAnswer>(LevelGuideCommandIds.ReadToolbox, "LevelGuide.ReadToolbox", arguments => services.Value.ReadToolbox(arguments));
        yield return Query<LevelGuideArguments, LevelGuideAnswer>(LevelGuideCommandIds.Read, "LevelGuide.Read", arguments => services.Value.Read(arguments));
        yield return Query<EngineGuideArguments, EngineGuideAnswer>(LevelGuideCommandIds.ReadEngine, "LevelGuide.ReadEngine", arguments => services.Value.ReadEngine(arguments));
        yield return Query<LevelGuideArguments, TriggerGuideAnswer>(LevelGuideCommandIds.ReadTriggers, "LevelGuide.ReadTriggers", arguments => services.Value.ReadTriggers(arguments));
        yield return Query<LevelGuideArguments, PlayTestGuideAnswer>(LevelGuideCommandIds.ReadPlay, "LevelGuide.ReadPlay", arguments => services.Value.ReadPlay(arguments));
        yield return Query<DesignGuideArguments, DesignGuideAnswer>(LevelGuideCommandIds.ReadDesign, "LevelGuide.ReadDesign", arguments => services.Value.ReadDesign(arguments));
    }
}
