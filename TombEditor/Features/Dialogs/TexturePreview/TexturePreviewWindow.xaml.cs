#nullable enable

using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using TombLib.LevelData;

namespace TombEditor.Features.Dialogs.TexturePreview;

/// <summary>
/// Borderless pop-up that previews a <see cref="LevelTexture"/>. Closes when it
/// loses focus.
/// </summary>
public partial class TexturePreviewWindow : Window
{
    public TexturePreviewWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;

        // Closed after the activation change has finished: closing during it hands the focus to another application.
        Deactivated += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Close));
        Loaded += OnLoaded;
    }

    // The view is first positioned while the control still has zero height; reset it once the layout is known.
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is TexturePreviewWindowViewModel vm)
            MapView.ResetVisibleTexture(vm.VisibleTexture);
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is TexturePreviewWindowViewModel old)
            old.PropertyChanged -= OnViewModelPropertyChanged;

        if (e.NewValue is TexturePreviewWindowViewModel vm)
        {
            vm.PropertyChanged += OnViewModelPropertyChanged;
            MapView.Attach(vm.MapSource);
            MapView.VisibleTexture = vm.VisibleTexture;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TexturePreviewWindowViewModel.VisibleTexture)
            && sender is TexturePreviewWindowViewModel vm)
            MapView.VisibleTexture = vm.VisibleTexture;
    }

    /// <summary>Convenience helper that sets the WPF owner from an HWND.</summary>
    public void SetOwnerFromHwnd(System.IntPtr hwnd)
    {
        if (hwnd == System.IntPtr.Zero)
            return;

        new WindowInteropHelper(this).Owner = hwnd;
    }
}
