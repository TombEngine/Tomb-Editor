namespace TombLib.Extensions;

/// <summary>
/// A heading that shows and hides the options below it (<see cref="ExtensionOption.Section"/>), such as <c>Advanced</c>.
/// </summary>
/// <param name="Title">The title that the user sees.</param>
public sealed record OptionSection(string Title)
{
    /// <summary>Gets a value indicating whether the options are hidden until the user opens the section.</summary>
    public bool IsFolded { get; init; } = true;
}
