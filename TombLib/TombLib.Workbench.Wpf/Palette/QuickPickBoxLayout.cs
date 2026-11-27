using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Nickelony.Toolkit.QuickPick.Wpf;

namespace TombLib.Workbench.Wpf.Palette;

/// <summary>
/// Layout and look fixes for the quick pick box that the DarkUI theme resources cannot make by a style, because the box is a lookless control of the Toolkit.
/// </summary>
/// <remarks>
/// The row list of the box is a type of the Toolkit that derives from <see cref="ListBox"/>. An implicit style is picked by the exact type, so the DarkUI list box style does not reach it and the
/// list is drawn with the template of the system style, which has a fixed 1 px padding inside its frame: the rows are 1 px narrower than the entry above them at each side. The list gets the
/// template of the DarkUI list box instead, which has no such padding. The cause is upstream (the row list should have a style of its own); this goes when the Toolkit gives it one.
/// <para>
/// The rows have no hover look either: the container style that the Toolkit sets inside the template of the box has a template with a trigger for the selected row only (the DarkUI list box item has
/// no hover trigger either, so the swap above does not matter for it). The rows get a container style of our own, the one of the Toolkit with the hover fill of the DarkUI menu items. This is
/// upstream as well (the default row style should mark the row under the pointer) and goes with it.
/// </para>
/// </remarks>
public static class QuickPickBoxLayout
{
    private const string RowListPartName = "PART_List";

    private static readonly Uri s_rowStylesUri = new("pack://application:,,,/TombLib.Workbench.Wpf;component/Palette/QuickPickRowStyles.xaml", UriKind.Absolute);

    private static Style? s_rowStyle;

    /// <summary>
    /// Makes the rows of the box as wide as its entry and marks the row under the pointer, now if the template of the box is applied and otherwise when the box is loaded. Without DarkUI list box style
    /// in the application the rows keep the width that the Toolkit gives them.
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

        if (list is ItemsControl rows)
            rows.ItemContainerStyle = GetRowStyle();

        return true;
    }

    private static Style GetRowStyle()
        => s_rowStyle ??= (Style)new ResourceDictionary { Source = s_rowStylesUri }["QuickPickRowItem"];

    private static ControlTemplate? FindListBoxTemplate()
        => Application.Current?.TryFindResource(typeof(ListBox)) is Style style
            ? style.Setters.OfType<Setter>().FirstOrDefault(static setter => setter.Property == Control.TemplateProperty)?.Value as ControlTemplate
            : null;
}
