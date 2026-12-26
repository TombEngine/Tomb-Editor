#nullable enable

using System.Windows;
using TombEditor.Settings;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.FlybyCamera;

public partial class FlybyCameraWindow : DialogView
{
    public FlybyCameraWindow()
    {
        InitializeComponent();

        // The WindowWidth binding in XAML is not applied to a view whose DataContext is assigned after construction.
        DataContextChanged += (_, _) =>
        {
            if (DataContext is FlybyCameraWindowViewModel vm)
                WindowWidth = vm.WindowWidth;
        };

        Loaded += OnLoaded;
        Closed += OnClosedHandler;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SettingsWindowPlacementStore.Remember(this, Editor.Instance.Settings, "FlybyCamera");

        if (DataContext is FlybyCameraWindowViewModel vm)
            vm.BeginPreview();
    }

    private void OnClosedHandler(object sender, System.EventArgs e)
    {
        if (DataContext is FlybyCameraWindowViewModel vm)
            vm.EndPreview();
    }
}
