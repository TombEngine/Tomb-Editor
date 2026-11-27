using System.Windows;
using System.Windows.Controls;

namespace TombIDE.Wpf.Studio;

/// <summary>
/// The container that the view of the Script mode offers for the studio of a session: the panel that the studio is the child of, and the window that owns what the studio opens. The window
/// is passed in with the panel (a studio never looks for the main window of the process), so a studio can be shown in any window that hosts the mode.
/// </summary>
/// <param name="Surface">The panel that shows the studio.</param>
/// <param name="Owner">The window that holds the panel.</param>
public sealed record StudioHostTarget(Decorator Surface, Window Owner);
