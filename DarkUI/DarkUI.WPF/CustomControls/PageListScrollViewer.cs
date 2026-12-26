using System.Windows.Controls;
using System.Windows.Input;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// Scrolls the page list of a tab control with the pages at its left. It leaves the arrow keys, Home and End to the tab control, which goes to another page with them; an ordinary
/// <see cref="ScrollViewer"/> takes the keys. The page that has the focus is scrolled into view without them.
/// </summary>
public sealed class PageListScrollViewer : ScrollViewer
{
    /// <summary>Does nothing: the keys belong to the tab control.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    { }
}
