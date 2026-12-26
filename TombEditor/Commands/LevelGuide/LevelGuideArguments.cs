#nullable enable

using System.ComponentModel;
using TombLib.AgentGuides;

namespace TombEditor.Commands.LevelGuide;

/// <summary>The arguments of <c>rules.toolbox</c>.</summary>
/// <param name="Section">The id of the one group to read, or <see langword="null"/> for the whole toolbox.</param>
public sealed record ToolboxArguments(
    [property: Description("The id of one group to read on its own, as sections of the answer lists them, for example something-to-stand-on, cameras or shape; without it the whole toolbox.")] string? Section = null);

/// <summary>The arguments of <c>rules.guide</c>, <c>rules.trigger-guide</c> and <c>rules.play-guide</c>.</summary>
/// <param name="Section">The id of the one section to read, or <see langword="null"/> for the whole guide.</param>
public sealed record LevelGuideArguments(
    [property: Description("The id of one section to read on its own, as sections of the answer lists them (in rules.guide for example jumps, water or lighting); without it the whole guide.")] string? Section = null);

/// <summary>The arguments of <c>rules.engine-guide</c>.</summary>
/// <param name="Section">The id of the one section to read, or <see langword="null"/> for the whole guide.</param>
/// <param name="Engine">The name of the engine, or <see langword="null"/> for the one of the level.</param>
/// <param name="Scripting">Whether to read the second part of the guide, on scripting in depth.</param>
public sealed record EngineGuideArguments(
    [property: Description("The id of one section to read on its own, as sections of the answer lists them; without it the whole guide.")] string? Section = null,
    [property: Description(EngineGuideAnswer.EngineArgument)] string? Engine = null,
    [property: Description(EngineGuideAnswer.ScriptingArgument)] bool Scripting = false);

/// <summary>The arguments of <c>rules.design-guide</c>.</summary>
/// <param name="Guide">The id of the guide to read, or <see langword="null"/> for the list of the guides.</param>
/// <param name="Section">The id of the one section to read, or <see langword="null"/> for the whole guide.</param>
/// <param name="Reference">Whether to read the reference of the guide instead of the guide.</param>
public sealed record DesignGuideArguments(
    [property: Description("The id of the guide to read, as guides of the answer lists them, for example tomb-raider-4; without it the list only.")] string? Guide = null,
    [property: Description("The id of one section to read on its own, as sections of the answer lists them; without it the whole guide.")] string? Section = null,
    [property: Description("Whether to read the reference of the guide instead: the numbers behind it, table by table, for planning in detail. False by default; the guide alone is enough for most levels.")] bool Reference = false);
