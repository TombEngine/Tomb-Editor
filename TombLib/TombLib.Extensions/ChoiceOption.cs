using System.Collections.Generic;

namespace TombLib.Extensions;

/// <summary>
/// An option that is one of several values.
/// </summary>
/// <param name="Name">The name of the option inside the extension.</param>
/// <param name="Title">The title that the user sees.</param>
/// <param name="Default">The value until the user changes it, which is the one of a choice.</param>
/// <param name="Choices">The choices, in their order.</param>
/// <example>
/// <code>
/// private static readonly ChoiceOption s_existing = new("existing", "When the file exists", Default: "ask",
/// [
///     new("ask", "Ask"),
///     new("replace", "Replace it") { Description = "The old file goes to the recycle bin." }
/// ])
/// {
///     Style = ChoiceStyle.Buttons
/// };
/// </code>
/// </example>
public sealed record ChoiceOption(string Name, string Title, string Default, IReadOnlyList<OptionChoice> Choices) : ExtensionOption<string>(Name, Title, Default)
{
    /// <summary>Gets how the choices are drawn. The stored value is the same for each style.</summary>
    public ChoiceStyle Style { get; init; }
}

/// <summary>
/// One choice of a <see cref="ChoiceOption"/>.
/// </summary>
/// <param name="Value">The value. Keep it, because it is stored.</param>
/// <param name="Title">The title that the user sees.</param>
public sealed record OptionChoice(string Value, string Title)
{
    /// <summary>Gets one or two sentences about the choice; empty for none. Radio buttons show the ones of all choices, and a list shows the one of the chosen value.</summary>
    public string Description { get; init; } = string.Empty;
}

/// <summary>
/// How the choices of a <see cref="ChoiceOption"/> are drawn. A later version can add some.
/// </summary>
public enum ChoiceStyle
{
    /// <summary>A drop-down list, which takes one row.</summary>
    List,

    /// <summary>Radio buttons below each other, for a few choices that the user should compare.</summary>
    Buttons
}
