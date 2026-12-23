#nullable enable

using PopUpInfo = TombLib.WPF.PopUpInfo;
using System;
using System.Windows;
using TombLib.Input;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Input;
using WadTool.Controls;
using WadTool.Notifications;

namespace WadTool.Features.Dialogs.StaticEditor;

/// <summary>Native WPF StaticEditor view with a Direct3D viewport and MVVM editing tools.</summary>
public partial class StaticEditorWindow : DialogView
{
    private readonly PanelRenderingStaticEditor _panel;
    private readonly PopUpInfo _popup = new();
    private StaticEditorWindowViewModel? _vm;

    public StaticEditorWindow()
    {
        InitializeComponent();

        TypedNumber.CommitWithoutKeyboard(this);

        _panel = new PanelRenderingStaticEditor();
        _panel.MouseDoubleClick += OnPanelMouseDoubleClick;
        _panel.PositionChanged += OnPanelPositionChanged;
        renderingHost.Child = _panel;

        DataContextChanged += OnDataContextChanged;
        Closed += OnClosed;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_vm is not null)
            _vm.Notifications.Posted -= OnNotificationPosted;

        _vm = e.NewValue as StaticEditorWindowViewModel;
        if (_vm is null)
            return;

        _vm.Notifications.Posted += OnNotificationPosted;
        _vm.AttachPanel(_panel);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _panel.Dispose();
        _popup.Dispose();

        _panel.MouseDoubleClick -= OnPanelMouseDoubleClick;
        _panel.PositionChanged -= OnPanelPositionChanged;

        if (_vm is not null)
        {
            _vm.Notifications.Posted -= OnNotificationPosted;
            _vm.Detach();
        }
    }

    private void OnPanelMouseDoubleClick(object? sender, PointerEventArgs e)
    {
        if (e.Button == PointerButtons.Left && _vm?.EditMeshCommand.CanExecute(null) == true)
            _vm.EditMeshCommand.Execute(null);
    }

    private void ShatterSearch_Click(object sender, RoutedEventArgs e)
    {
        shatterSoundCombo.Focus();
        shatterSoundCombo.IsDropDownOpen = true;
    }

    private void OnPanelPositionChanged() => _vm?.RefreshPositionFromPanel();

    private void OnNotificationPosted(Notification notification)
        => PopUpInfo.Show(_popup, null, _panel, notification.Text, notification.Type);
}
