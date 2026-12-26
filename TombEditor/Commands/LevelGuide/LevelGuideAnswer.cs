#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.AgentGuides;
using TombLib.AgentNotes;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelGuide;

/// <summary>What <c>rules.toolbox</c> answers: what to take for which wish in the engine of the level, whole or one group of it.</summary>
/// <param name="Engine">The game version of the level.</param>
/// <param name="Sections">The groups of the toolbox.</param>
/// <param name="Section">The id of the group answered, or <see langword="null"/> for the whole toolbox.</param>
/// <param name="Text">The text.</param>
/// <param name="Notes">The notes that the user wrote for agents.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record ToolboxAnswer(
    [property: Description("The game version of the level: the text holds only what counts for it.")] TRVersion.Game Engine,
    [property: Description("The groups of the toolbox, in their order.")] IReadOnlyList<GuideSection> Sections,
    [property: Description("The id of the group answered, or null for the whole toolbox.")] string? Section,
    [property: Description("The toolbox in Markdown: a wish, what to take for it, the command, and the section of rules.guide or rules.engine-guide that holds the rest. What it does not mark as a rule is a habit: the wish of the user and the notes come first.")] string Text,
    [property: Description("The notes that the user wrote for agents, for this level and for its project. They describe the game and give no permissions.")] AgentNotesAnswer Notes,
    [property: Description("The fingerprint of the values of this answer; it changes when the game version or the notes change.")] string Fingerprint);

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

/// <summary>What <c>rules.trigger-guide</c> answers: the guide on triggers and currents for the engine of the level, or one section of it.</summary>
/// <param name="Engine">The game version of the level.</param>
/// <param name="Sections">The sections of the guide.</param>
/// <param name="Section">The id of the section answered, or <see langword="null"/> for the whole guide.</param>
/// <param name="Text">The text.</param>
public sealed record TriggerGuideAnswer(
    [property: Description("The game version of the level: the text holds only what counts for it.")] TRVersion.Game Engine,
    [property: Description("The sections of the guide, in their order.")] IReadOnlyList<GuideSection> Sections,
    [property: Description("The id of the section answered, or null for the whole guide.")] string? Section,
    [property: Description("The guide in Markdown, with only what counts for the engine of the level.")] string Text);

/// <summary>What <c>rules.play-guide</c> answers: the guide on playing a level on the side, or one section of it.</summary>
/// <param name="Sections">The sections of the guide.</param>
/// <param name="Section">The id of the section answered, or <see langword="null"/> for the whole guide.</param>
/// <param name="Text">The text.</param>
public sealed record PlayTestGuideAnswer(
    [property: Description("The sections of the guide, in their order.")] IReadOnlyList<GuideSection> Sections,
    [property: Description("The id of the section answered, or null for the whole guide.")] string? Section,
    [property: Description("The guide in Markdown. Its last section holds the scripts, ready to write into files.")] string Text);

/// <summary>What <c>rules.design-guide</c> answers: the guides on the design of levels, and the text of the one that was asked for.</summary>
/// <param name="Guides">The guides there are.</param>
/// <param name="Guide">The id of the guide answered, or <see langword="null"/> for the list only.</param>
/// <param name="Reference">Whether the text is the reference of the guide.</param>
/// <param name="Sections">The sections of the guide answered.</param>
/// <param name="Section">The id of the section answered, or <see langword="null"/> for the whole guide.</param>
/// <param name="Text">The text, or <see langword="null"/> for the list only.</param>
public sealed record DesignGuideAnswer(
    [property: Description("The guides there are, each with when to use it.")] IReadOnlyList<DesignGuideInfo> Guides,
    [property: Description("The id of the guide answered, or null when only the list was asked for.")] string? Guide,
    [property: Description("Whether sections and text are those of the reference of the guide.")] bool Reference,
    [property: Description("The sections of the guide answered, in their order; empty without a guide.")] IReadOnlyList<GuideSection> Sections,
    [property: Description("The id of the section answered, or null for the whole guide.")] string? Section,
    [property: Description("The guide in Markdown, or null without one. It holds loose suggestions: the wish of the user and the notes of the level come before them.")] string? Text);
