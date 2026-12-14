#nullable enable

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using TombLib.Workbench.Keys;
using WadTool.Services;

namespace WadTool.Commands;

/// <summary>
/// Tells the key bindings whether the keyboard focus is in the tree of the destination wad and not in a text input, which opens the editor tier of the key bindings for
/// the commands that are declared <see cref="KeyScope.Editor"/>.
/// </summary>
/// <remarks>
/// <para>
/// The key Delete worked on the destination tree only: the handler hung on the key event of that tree, and it let the text inputs that the tree hosts (the notes, the
/// search box, the game version) keep their own Delete. The editor tier is where the commands of the objects live, so the probe says yes inside the tree and no inside a
/// <see cref="TextBoxBase"/>, a <see cref="PasswordBox"/> or a <see cref="ComboBox"/>, and no in the 3D view, the source tree and the rest of the window. The commands of the
/// file, the reference level and the tools are <see cref="KeyScope.Global"/> and work wherever the focus is, text boxes included, as the window-level keys did.
/// </para>
/// </remarks>
public sealed class WadTreeFocus : IEditorFocusProbe
{
    private readonly Func<IInputElement?> _getFocusedElement;
    private readonly Func<DependencyObject?> _getTree;

    /// <summary>Initializes a new instance of the <see cref="WadTreeFocus"/> class over the keyboard focus and the tree of the main window.</summary>
    /// <param name="slot">The holder of the main window, which has the tree.</param>
    public WadTreeFocus(WadToolWindowSlot slot)
        : this(static () => Keyboard.FocusedElement, () => slot.Window?.DestinationTree)
    { }

    /// <summary>Initializes a new instance of the <see cref="WadTreeFocus"/> class over sources of the focused element and of the tree, for a test.</summary>
    /// <param name="getFocusedElement">Returns the element that has the keyboard focus, or <see langword="null"/> for none.</param>
    /// <param name="getTree">Returns the tree whose objects the editor commands change, or <see langword="null"/> when there is none.</param>
    public WadTreeFocus(Func<IInputElement?> getFocusedElement, Func<DependencyObject?> getTree)
    {
        _getFocusedElement = getFocusedElement;
        _getTree = getTree;
    }

    /// <inheritdoc />
    public bool IsEditorFocused
    {
        get
        {
            if (_getFocusedElement() is not DependencyObject focused || focused is TextBoxBase or PasswordBox or ComboBox)
                return false;

            return _getTree() is { } tree && IsInside(focused, tree);
        }
    }

    // The focus of a text input that is part of a combo box is a text box, which the pattern above already refuses.
    private static bool IsInside(DependencyObject element, DependencyObject tree)
    {
        for (DependencyObject? current = element; current is not null; current = GetParent(current))
        {
            if (ReferenceEquals(current, tree))
                return true;
        }

        return false;
    }

    private static DependencyObject? GetParent(DependencyObject element)
    {
        if (element is Visual or Visual3D)
            return VisualTreeHelper.GetParent(element) ?? LogicalTreeHelper.GetParent(element);

        return LogicalTreeHelper.GetParent(element);
    }
}
