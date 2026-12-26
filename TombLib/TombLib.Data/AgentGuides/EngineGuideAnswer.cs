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
public sealed record EngineGuideAnswer(
    [property: Description("The game version that the guide is for.")] TRVersion.Game Engine,
    [property: Description("Whether the engine has a guide: TombEngine, TRX (TR1X, TR2X, TR3X) and TRNG have one. For the original games there is none; do not use the guide of another engine for them.")] bool HasGuide,
    [property: Description("The sections of the guide, in their order; empty without a guide.")] IReadOnlyList<GuideSection> Sections,
    [property: Description("The id of the section answered, or null for the whole guide.")] string? Section,
    [property: Description("The guide in Markdown, or null without one. It holds facts read from the source of the engine; only its last section, Common practice, holds suggestions, and the wish of the user comes before them.")] string? Text)
{
    /// <summary>Reads the guide of an engine, or one section of it.</summary>
    /// <param name="game">The game version.</param>
    /// <param name="section">The id of the section, or <see langword="null"/> for the whole guide.</param>
    /// <returns>The answer; one without a text for an engine that has no guide.</returns>
    /// <exception cref="ArgumentException">The guide has no section of the id. The message lists those it has.</exception>
    public static EngineGuideAnswer Of(TRVersion.Game game, string? section)
    {
        if (EngineGuide.Of(game) is not { } guide)
            return new EngineGuideAnswer(game, false, [], null, null);

        string text = section is null
            ? guide.Whole
            : guide.FindSection(section) ?? throw new ArgumentException(guide.DescribeMissing(section));

        return new EngineGuideAnswer(game, true, guide.Sections, section, text);
    }
}
