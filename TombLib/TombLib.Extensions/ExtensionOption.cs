namespace TombLib.Extensions;

/// <summary>
/// An option of an extension, described as plain data. The program shows it in the options, in the section of the extension, and stores its value. The kinds are
/// <see cref="SwitchOption"/>, <see cref="NumberOption"/>, <see cref="TextOption"/>, <see cref="ChoiceOption"/>, <see cref="CheckListOption"/> and <see cref="FileOption"/>.
/// </summary>
/// <param name="Name">The name of the option inside the extension: letters, digits, <c>-</c> and <c>_</c>. Keep it, because the value is stored under it.</param>
/// <param name="Title">The title that the user sees.</param>
/// <example>
/// The options of an exporter, which the program draws in the order in which they are added:
/// <code>
/// private static readonly OptionSection s_advanced = new("Advanced");
///
/// private static readonly SwitchOption s_afterSave = new("afterSave", "Export after each save");
///
/// private static readonly FileOption s_folder = new("folder", "Folder", FileOptionKind.Folder)
/// {
///     Description = "Without a folder, the files are written beside the level.",
///     EnabledBy = s_afterSave
/// };
///
/// private static readonly NumberOption s_scale = new("scale", "Scale", Default: 1, Minimum: 0.1, Maximum: 100) { Decimals = 1, Section = s_advanced };
/// </code>
/// </example>
public abstract record ExtensionOption(string Name, string Title)
{
    /// <summary>Gets one or two sentences about the option, which the user reads below it; empty for none.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>
    /// Gets the switch without which the option has no effect, or <see langword="null"/>. While the switch is off, or gray itself, the option is gray. It keeps its value, which can still be
    /// read. The switch has to be added before the option.
    /// </summary>
    public SwitchOption? EnabledBy { get; init; }

    /// <summary>
    /// Gets the section that shows the option, or <see langword="null"/> for none. All options with an equal section are in it together, where the first of them was added.
    /// </summary>
    public OptionSection? Section { get; init; }
}

/// <summary>
/// An option with a value of a type, which <see cref="IExtensionOptions"/> reads.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <param name="Name">The name of the option inside the extension.</param>
/// <param name="Title">The title that the user sees.</param>
/// <param name="Default">The value until the user changes it.</param>
public abstract record ExtensionOption<T>(string Name, string Title, T Default) : ExtensionOption(Name, Title);
