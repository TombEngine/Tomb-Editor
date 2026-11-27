#nullable enable

using System.Windows;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.FlybyCamera;

public partial class FlybyCameraWindow : DialogView
{
    public FlybyCameraWindow()
    {
        InitializeComponent();

        // The Width binding in XAML is not applied to a window whose DataContext is assigned after construction.
        DataContextChanged += (_, _) =>
        {
            if (DataContext is FlybyCameraWindowViewModel vm)
                Width = vm.WindowWidth;
        };

        Loaded += OnLoaded;
        Closed += OnClosedHandler;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        WindowConfiguration.ConfigureWindow(this, Editor.Instance.Configuration, "FormFlybyCamera");

        if (DataContext is FlybyCameraWindowViewModel vm)
            vm.BeginPreview();
    }

    private void OnClosedHandler(object sender, System.EventArgs e)
    {
        if (DataContext is FlybyCameraWindowViewModel vm)
            vm.EndPreview();
    }
}
