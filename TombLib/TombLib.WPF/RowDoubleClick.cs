#nullable enable

using DarkUI.WPF.Extensions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace TombLib.WPF;

/// <summary>
/// Attached behavior that runs a command on a double click on a row of a list, and not on its scroll bar, its empty area, the header of a group or a button in the row, such as the arrow that expands it. The parameter of the command is the item of the row.
/// </summary>
public static class RowDoubleClick
{
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(ICommand), typeof(RowDoubleClick), new PropertyMetadata(null, OnCommandChanged));

    public static ICommand? GetCommand(DependencyObject element) => (ICommand?)element.GetValue(CommandProperty);

    public static void SetCommand(DependencyObject element, ICommand? value) => element.SetValue(CommandProperty, value);

    private static void OnCommandChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not ItemsControl list)
            return;

        list.MouseDoubleClick -= OnMouseDoubleClick;

        if (e.NewValue is not null)
            list.MouseDoubleClick += OnMouseDoubleClick;
    }

    private static void OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton is not MouseButton.Left || sender is not ItemsControl list || e.OriginalSource is not DependencyObject source)
            return;

        // The header of a group is in a container of its own.
        if (ItemsControl.ContainerFromElement(list, source) is not FrameworkElement container || container is GroupItem)
            return;

        // A button takes its clicks itself.
        if (source.FindAncestorOrSelf<ButtonBase>() is { } button && button.IsDescendantOf(container))
            return;

        if (GetCommand(list) is { } command && command.CanExecute(container.DataContext))
            command.Execute(container.DataContext);
    }
}
