namespace TombEditor.Extensions;

/// <summary>
/// An option that is a line of text.
/// </summary>
/// <param name="Name">The name of the option inside the extension.</param>
/// <param name="Title">The title that the user sees.</param>
/// <param name="Default">The value until the user changes it.</param>
public sealed record TextOption(string Name, string Title, string Default = "") : ExtensionOption<string>(Name, Title, Default);
