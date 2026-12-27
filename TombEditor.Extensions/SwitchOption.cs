namespace TombEditor.Extensions;

/// <summary>
/// An option that is on or off.
/// </summary>
/// <param name="Name">The name of the option inside the extension.</param>
/// <param name="Title">The title that the user sees.</param>
/// <param name="Default">The value until the user changes it.</param>
public sealed record SwitchOption(string Name, string Title, bool Default = false) : ExtensionOption<bool>(Name, Title, Default);
