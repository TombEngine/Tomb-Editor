namespace TombLib.Extensions;

/// <summary>
/// What an extension shows in the status bar of the program (<see cref="IExtensionStatusBar"/>).
/// </summary>
/// <param name="Text">
/// The text, in one line. A few words are best: a longer one ends in dots, and the tooltip has the whole.
/// </param>
public sealed record StatusItem(string Text)
{
    /// <summary>Gets the state, which gives the item the color and the symbol that the program has for it.</summary>
    public StatusItemState State { get; init; }

    /// <summary>
    /// Gets the symbol before the text as the path of a PNG file inside the folder of the extension, such as <c>Icons/backup.png</c>, or <see langword="null"/> for none. It is drawn 12 units large, so 24
    /// or 36 pixels look sharp on every screen. A warning and an error have the symbol of the program in its place.
    /// </summary>
    public string? Icon { get; init; }

    /// <summary>Gets what the tooltip says below the name of the extension and the text, or <see langword="null"/> for nothing more.</summary>
    public string? ToolTip { get; init; }

    /// <summary>
    /// Gets the command that a click runs, which the extension has added (<see cref="IExtensionRegistration.Add(ExtensionCommand)"/>), or <see langword="null"/> for an item that only shows something. While
    /// the command is not available, a click tells the user why.
    /// </summary>
    public ExtensionCommand? Command { get; init; }

    /// <summary>
    /// Gets the place among the items of the extensions: one with a higher number is further left. Items with the same number are in the order of the ids of their extensions. The one that is furthest left is the first
    /// that moves behind the button when the bar gets short.
    /// </summary>
    public int Order { get; init; }
}

/// <summary>
/// How things stand with what an item of the status bar shows. A later version can add some.
/// </summary>
public enum StatusItemState
{
    /// <summary>All is well.</summary>
    Normal,

    /// <summary>Something that the user should look at.</summary>
    Warning,

    /// <summary>Something that did not work.</summary>
    Error
}
