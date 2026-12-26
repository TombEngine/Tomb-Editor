#nullable enable

using System;
using System.ComponentModel;
using System.Windows;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.SoundSource;

public partial class SoundSourceWindow : DialogView
{
    public SoundSourceWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    // Scroll the current selection
    // into view on first show, plus on each subsequent selection change.
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ScrollToSelection();
        if (DataContext is SoundSourceWindowViewModel vm)
        {
            // Unsubscribe first so a repeated Loaded never double-subscribes.
            vm.ShownSounds.PropertyChanged -= OnShownSoundsChanged;
            vm.ShownSounds.PropertyChanged += OnShownSoundsChanged;
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (DataContext is SoundSourceWindowViewModel vm)
            vm.ShownSounds.PropertyChanged -= OnShownSoundsChanged;
    }

    private void OnShownSoundsChanged(object? sender, PropertyChangedEventArgs e) => ScrollToSelection();

    private void ScrollToSelection()
    {
        if (soundList.SelectedItem is not null)
            soundList.ScrollIntoView(soundList.SelectedItem);
    }
}
