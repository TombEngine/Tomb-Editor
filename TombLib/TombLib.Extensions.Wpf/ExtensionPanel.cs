using System;
using System.Diagnostics.CodeAnalysis;
using System.Windows;

namespace TombLib.Extensions.Wpf;

/// <summary>
/// A panel of an extension (<see cref="IExtensionPanels"/>).
/// </summary>
/// <param name="Name">The name of the panel inside the extension: letters, digits, <c>-</c> and <c>_</c>. Keep it, because the layouts and the keys of the user are stored under it.</param>
/// <param name="Title">The title that the user sees.</param>
/// <param name="Create">
/// Makes the content, on the UI thread, when the panel is shown for the first time. The content stays until the program ends, also while the panel is hidden or the user changes the layout, so it is made only once unless it fails. While the panel is
/// hidden, the content is in no window. TombIDE makes a content for each open project (<see cref="PanelPlace.ProjectFolder"/>), which stays until the project is closed.
/// </param>
[Experimental(ExperimentalTypes.Panels)]
public sealed record ExtensionPanel(string Name, string Title, Func<PanelPlace, FrameworkElement> Create)
{
    /// <summary>
    /// Gets the icon as the path of a PNG file inside the folder of the extension, such as <c>Icons/notes.png</c>, or <see langword="null"/> for the common icon of extensions. It is drawn 16 units large, so 32 or 48 pixels
    /// look sharp on every screen.
    /// </summary>
    public string? Icon { get; init; }

    /// <summary>Gets the side of the main window of Tomb Editor, or of the script editor of TombIDE, where the panel appears first. After that it is where the user puts it.</summary>
    public PanelSide Side { get; init; } = PanelSide.Right;

    /// <summary>Gets the first size of the panel in units of WPF. A panel that begins as a tab beside others has the size of those.</summary>
    public Size Size { get; init; } = new(300.0, 400.0);

    /// <summary>
    /// Gets a value indicating whether the panel is shown the first time that the program runs with the extension, in TombIDE in the first project whose script editor starts. After that the user decides. Leave it off for a panel that only some levels need.
    /// </summary>
    public bool IsShownAtFirst { get; init; }
}
