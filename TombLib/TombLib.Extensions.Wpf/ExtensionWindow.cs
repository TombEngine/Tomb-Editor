using System;
using System.Diagnostics.CodeAnalysis;
using System.Windows;

namespace TombLib.Extensions.Wpf;

/// <summary>
/// A window of an extension (<see cref="IExtensionWindows"/>).
/// </summary>
/// <param name="Name">The name of the window inside the extension: letters, digits, <c>-</c> and <c>_</c>. The program keeps the size and the place of a window with a <see cref="Size"/> under it.</param>
/// <param name="Title">The title that the user sees.</param>
/// <param name="Create">Makes the content, on the UI thread, each time that the window opens.</param>
[Experimental(ExperimentalTypes.Panels)]
public sealed record ExtensionWindow(string Name, string Title, Func<OpenWindow, FrameworkElement> Create)
{
    /// <summary>Gets the first size of the window in units of WPF, or <see langword="null"/> for a window that is as large as its content. It never opens larger than the screen.</summary>
    public Size? Size { get; init; }

    /// <summary>Gets a value indicating whether the user can change the size. The program keeps the new size only when <see cref="Size"/> gives a first one.</summary>
    public bool CanResize { get; init; } = true;

    /// <summary>
    /// Gets what is asked, on the UI thread, when the user closes the window; <see langword="false"/> keeps it open. It is not asked when the program ends or the extension closes the window itself.
    /// </summary>
    public Func<bool>? CanClose { get; init; }
}
