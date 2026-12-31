namespace TombLib.Extensions;

/// <summary>
/// An option of an extension, described as plain data. The program shows it in the options, in the section of the extension, and stores its value. The kinds are
/// <see cref="SwitchOption"/>, <see cref="NumberOption"/>, <see cref="TextOption"/>, <see cref="ChoiceOption"/>, <see cref="CheckListOption"/>, <see cref="ColorOption"/> and <see cref="FileOption"/>.
/// A <see cref="ButtonOption"/> has no value and runs code of the extension.
/// </summary>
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
public abstract record ExtensionOption
{
    // The program has to know how to draw and how to store each kind, so all of them are in this library.
    private protected ExtensionOption(string name, string title)
    {
        Name = name;
        Title = title;
    }

    /// <summary>Gets the name of the option inside the extension: letters, digits, <c>-</c> and <c>_</c>. Keep it, because the value is stored under it.</summary>
    public string Name { get; init; }

    /// <summary>Gets the title that the user sees.</summary>
    public string Title { get; init; }

    /// <summary>Gets one or two sentences about the option, which the user reads below it; empty for none.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>
    /// Gets the switch without which the option has no effect, or <see langword="null"/>. While the switch is off, or gray itself, the option is gray. It keeps its value, which can still be
    /// read. The switch has to be added before the option.
    /// </summary>
    public SwitchOption? EnabledBy { get; init; }

    /// <summary>
    /// Gets the switch that takes the place of the option, or <see langword="null"/>: while it is on, the option is gray, as with <see cref="EnabledBy"/> while that one is off. It is for a switch such as
    /// "Use the folder of the level" with the own folder below it. The switch has to be added before the option.
    /// </summary>
    public SwitchOption? DisabledBy { get; init; }

    /// <summary>
    /// Gets the section that shows the option, or <see langword="null"/> for none. All options with an equal section are in it together, where the first of them was added.
    /// </summary>
    public OptionSection? Section { get; init; }

    /// <summary>
    /// Gets whether the page of the options shows the option. One that it does not show is what the extension remembers by itself with <see cref="IExtensionOptions.SetAsync{T}"/>, such as the state of a command that is a switch,
    /// or the folder that was used last. The values of a command are always shown.
    /// </summary>
    public bool IsOnPage { get; init; } = true;
}

/// <summary>
/// An option with a value of a type, which <see cref="IExtensionOptions"/> reads.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
public abstract record ExtensionOption<T> : ExtensionOption
{
    private protected ExtensionOption(string name, string title, T defaultValue)
        : base(name, title)
        => Default = defaultValue;

    /// <summary>Gets the value until the user changes it.</summary>
    public T Default { get; init; }
}
