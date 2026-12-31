#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData;

namespace TombLib.AgentGuides;

/// <summary>What a command answers that hands over the guide of an engine (<see cref="EngineGuide"/>), or one section of it.</summary>
/// <param name="Engine">The game version.</param>
/// <param name="HasGuide">Whether the engine has a guide.</param>
/// <param name="Sections">The sections of the guide.</param>
/// <param name="Section">The id of the section answered, or <see langword="null"/> for the whole guide.</param>
/// <param name="Text">The text, or <see langword="null"/> for an engine without a guide.</param>
/// <param name="Scripting">Whether the text is the second part of the guide, on scripting in depth.</param>
/// <param name="More">A line that names the second part, or <see langword="null"/> when there is none or it is the one answered.</param>
public sealed record EngineGuideAnswer(
    [property: Description("The game version that the guide is for.")] TRVersion.Game Engine,
    [property: Description("Whether the engine has a guide: TombEngine, TRX (TR1X, TR2X, TR3X) and TRNG have one. For the original games there is none; do not use the guide of another engine for them.")] bool HasGuide,
    [property: Description("The sections of the guide, in their order; empty without a guide.")] IReadOnlyList<GuideSection> Sections,
    [property: Description("The id of the section answered, or null for the whole guide.")] string? Section,
    [property: Description("The guide in Markdown, or null without one. It holds facts read from the source of the engine; only its last section, Common practice, holds suggestions, and the wish of the user comes before them.")] string? Text,
    [property: Description("Whether the text is the second part of the guide, on scripting in depth.")] bool Scripting,
    [property: Description("What the second part of the guide holds and how to read it, or null when there is none or it is the one answered.")] string? More)
{
    /// <summary>The description of the argument that names another engine, for the commands that hand over a guide.</summary>
    public const string EngineArgument = "The engine whose guide to read, for bringing a project from one engine to another: TombEngine, TR1X, TR2X, TR3X, TRNG or TRNGCE. Without it the engine that you work with.";

    /// <summary>The description of the argument that asks for the second part, for the commands that hand over a guide.</summary>
    public const string ScriptingArgument = "Whether to read the second part of the guide instead: scripting in depth, with worked setups. Only TRNG has one. False by default.";

    private const string ScriptingHint = "There is a second part on scripting in depth (TriggerGroup, GlobalTrigger, Organizer, Parameters, Customize, Animation, worked setups): read it with scripting true when a setup needs more than a few simple script lines.";

    /// <summary>Reads the guide of an engine, or one section of it.</summary>
    /// <param name="game">The game version that the agent works with.</param>
    /// <param name="section">The id of the section, or <see langword="null"/> for the whole guide.</param>
    /// <param name="engine">The name of another engine whose guide to read (<see cref="EngineGuide.ParseEngine"/>), or <see langword="null"/> for the one of <paramref name="game"/>.</param>
    /// <param name="scripting">Whether to read the second part of the guide, on scripting in depth.</param>
    /// <returns>The answer; one without a text for an engine that has no guide.</returns>
    /// <exception cref="ArgumentException">There is no engine of the name, the guide has no second part, or it has no section of the id. The message lists the engines or the sections that there are.</exception>
    public static EngineGuideAnswer Of(TRVersion.Game game, string? section, string? engine = null, bool scripting = false)
    {
        if (engine is not null)
            game = EngineGuide.ParseEngine(engine);

        if (EngineGuide.Of(game) is not { } guide)
            return new EngineGuideAnswer(game, false, [], null, null, false, null);

        GuideText? second = EngineGuide.OfScripting(game);

        if (scripting)
            guide = second ?? throw new ArgumentException($"The guide of {game} has no second part on scripting.");

        string text = section is null
            ? guide.Whole
            : guide.FindSection(section) ?? throw new ArgumentException(guide.DescribeMissing(section));

        return new EngineGuideAnswer(game, true, guide.Sections, section, text, scripting, scripting || second is null ? null : ScriptingHint);
    }
}
