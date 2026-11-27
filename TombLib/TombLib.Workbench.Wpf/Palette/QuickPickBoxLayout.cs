using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Nickelony.Toolkit.QuickPick.Wpf;

namespace TombLib.Workbench.Wpf.Palette;

/// <summary>
/// Layout fixes for the quick pick box that the DarkUI theme resources cannot make by a style, because the box is a lookless control of the Toolkit.
/// </summary>
/// <remarks>
/// The row list of the box is a type of the Toolkit that derives from <see cref="ListBox"/>. An implicit style is picked by the exact type, so the DarkUI list box style does not reach it and the
/// list is drawn with the template of the system style, which has a fixed 1 px padding inside its frame: the rows are 1 px narrower than the entry above them at each side. The list gets the
/// template of the DarkUI list box instead, which has no such padding. The cause is upstream (the row list should have a style of its own); this goes when the Toolkit gives it one.
/// </remarks>
public static class QuickPickBoxLayout
{
    private const string RowListPartName = "PART_List";

    /// <summary>
    /// Makes the rows of the box as wide as its entry, now if the template of the box is applied and otherwise when the box is loaded. Without DarkUI list box style in the application nothing changes.
    /// </summary>
    /// <param name="box">The box.</param>
    public static void AlignRowsWithEntry(QuickPickBox box)
    {
        if (!TryAlign(box))
            box.Loaded += OnLoaded;
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not QuickPickBox box)
            return;

        if (TryAlign(box))
            box.Loaded -= OnLoaded;
    }

    private static bool TryAlign(QuickPickBox box)
    {
        box.ApplyTemplate();

        if (box.Template?.FindName(RowListPartName, box) is not Control list)
            return false;

        if (FindListBoxTemplate() is { } template)
            list.Template = template;

        return true;
    }

    private static ControlTemplate? FindListBoxTemplate()
        => Application.Current?.TryFindResource(typeof(ListBox)) is Style style
            ? style.Setters.OfType<Setter>().FirstOrDefault(static setter => setter.Property == Control.TemplateProperty)?.Value as ControlTemplate
            : null;
}
