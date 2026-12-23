#nullable enable

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TombLib.WPF;

/// <summary>Attached behavior that runs a command on a double click on a row of a list, and not on its scroll bar or its empty area.</summary>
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

        if (ItemsControl.ContainerFromElement(list, source) is null)
            return;

        if (GetCommand(list) is { } command && command.CanExecute(null))
            command.Execute(null);
    }
}
