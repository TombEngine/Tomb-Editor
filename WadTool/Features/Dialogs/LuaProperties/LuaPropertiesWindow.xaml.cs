#nullable enable

using System.Windows;
using TombLib.WPF.Dialogs;

namespace WadTool.Features.Dialogs.LuaProperties;

public partial class LuaPropertiesWindow : DialogView
{
    public LuaPropertiesWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    // Scroll the initially selected object into view on first show.
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (objectsList.SelectedItem is not null)
            objectsList.ScrollIntoView(objectsList.SelectedItem);
    }
}
