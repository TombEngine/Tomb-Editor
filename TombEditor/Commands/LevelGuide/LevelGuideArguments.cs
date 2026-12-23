#nullable enable

using System.ComponentModel;

namespace TombEditor.Commands.LevelGuide;

/// <summary>The arguments of <c>rules.guide</c>.</summary>
/// <param name="Section">The id of the one section to read, or <see langword="null"/> for the whole guide.</param>
public sealed record LevelGuideArguments(
    [property: Description("The id of one section to read on its own, as sections lists them (for example jumps, water or lighting); without it the whole guide.")] string? Section = null);
