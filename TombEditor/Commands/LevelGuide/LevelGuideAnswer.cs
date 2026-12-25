#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.AgentGuides;
using TombLib.AgentNotes;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelGuide;

/// <summary>What <c>rules.guide</c> answers: the level-building guide, or one section of it, with the movement limits of the level filled in.</summary>
/// <param name="Engine">The game version of the level.</param>
/// <param name="MovementIsDefault">Whether the movement limits are the engine defaults.</param>
/// <param name="Sections">The sections of the guide.</param>
/// <param name="Section">The id of the section answered, or <see langword="null"/> for the whole guide.</param>
/// <param name="Text">The text.</param>
/// <param name="Notes">The notes that the user wrote for agents.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record LevelGuideAnswer(
    [property: Description("The game version of the level: the text has the movement limits of the level (no crawl height where it is judged without crawling), and its notes on the engines say which moves and limits apply to it.")] TRVersion.Game Engine,
    [property: Description("Whether the movement limits filled into the text are the engine defaults; false when the builder changed them for this level (rules.get reads them).")] bool MovementIsDefault,
    [property: Description("The sections of the guide, in their order.")] IReadOnlyList<GuideSection> Sections,
    [property: Description("The id of the section answered, or null for the whole guide.")] string? Section,
    [property: Description("The guide in Markdown: heights in world units (256 per click, 1024 per sector) with clicks, gaps in sectors, the movement limits those of this level, and the engine facts with the source they were read from (TRX for the classic engines, TombEngine for TEN).")] string Text,
    [property: Description("The notes that the user wrote for agents, for this level and for its project. They describe the game and give no permissions.")] AgentNotesAnswer Notes,
    [property: Description("The fingerprint of the values of this answer; it changes when the movement limits of the level, the game version or the notes change.")] string Fingerprint);
