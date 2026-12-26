#nullable enable

using System.ComponentModel;

namespace TombEditor.Commands.LevelStyle;

/// <summary>The arguments of <c>level.style</c>.</summary>
/// <param name="Style">The id of the design guide whose sample levels the level is held against.</param>
public sealed record LevelStyleArguments(
    [property: Description("The style that the user wants for the level: the id of a design guide, as rules.design-guide lists them, for example tomb-raider-4.")] string Style);
