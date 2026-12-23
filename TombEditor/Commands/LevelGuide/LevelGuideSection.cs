#nullable enable

using System.ComponentModel;

namespace TombEditor.Commands.LevelGuide;

/// <summary>A section of the level-building guide.</summary>
/// <param name="Id">The id of the section: its title in lower case, with dashes.</param>
/// <param name="Title">The title of the section.</param>
public sealed record LevelGuideSection(
    [property: Description("The id of the section, to pass as section to read it on its own.")] string Id,
    [property: Description("The title of the section.")] string Title);
