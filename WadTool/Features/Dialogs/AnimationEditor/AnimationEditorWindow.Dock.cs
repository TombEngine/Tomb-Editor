#nullable enable

using DarkUI.WPF.AvalonDock;
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>Dockable panel handling of the Animation Editor window.</summary>
public partial class AnimationEditorWindow
{
    // Bumped when the default arrangement changes, so layouts saved for an older arrangement are dropped.
    private const int DockLayoutVersion = 2;

    private const string BlendingPanelId = "animationBlending";
    private const string RootMotionPanelId = "rootMotion";
    private const string TransformPanelId = "transform";

    private void RestoreDockLayout()
    {
        if (_vm is null)
            return;

        if (_vm.Configuration.AnimationEditor_DockLayoutVersion == DockLayoutVersion)
            _dock.Load(_vm.Configuration.AnimationEditor_DockLayout);
        _vm.KeyFrame.PropertyChanged += OnKeyFramePropertyChanged;

        // Layouts saved while the timeline was not floatable still carry that flag.
        if (_dock.Find("timeline") is { } timeline)
            timeline.CanFloat = true;

        ApplyFixedPanelHeights();

        ApplyProjectPanels();
    }

    // Panels with a fixed set of controls get the height that those need; the animation and bone lists take the extra space.
    private void ApplyFixedPanelHeights()
    {
        foreach (string contentId in (string[])["currentAnimation", BlendingPanelId, TransformPanelId, RootMotionPanelId, "boundingBox"])
        {
            if (_dock.Find(contentId) is { } panel)
                _dock.SetFixedHeight(contentId, DockMinimumSizes.GetPanelMinimum(panel).Height);
        }
    }

    private void ApplyProjectPanels()
    {
        if (_vm is null)
            return;

        // TombEngine only panels follow the project type, whatever the saved layout says.
        _dock.SetShown(BlendingPanelId, _vm.HasBlending);
        _dock.SetShown(RootMotionPanelId, _vm.HasRootMotion);
        blendingMenuItem.Visibility = _vm.HasBlending ? Visibility.Visible : Visibility.Collapsed;
        rootMotionMenuItem.Visibility = _vm.HasRootMotion ? Visibility.Visible : Visibility.Collapsed;

        UpdateTransformTitle();
    }

    private void OnKeyFramePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AnimationEditorKeyFrame.TransformHeader))
            UpdateTransformTitle();
    }

    private void UpdateTransformTitle()
    {
        if (_dock.Find(TransformPanelId) is { } anchorable && _vm is not null && !string.IsNullOrEmpty(_vm.KeyFrame.TransformHeader))
            anchorable.Title = _vm.KeyFrame.TransformHeader;
    }

    private void OnViewMenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem menu)
            return;

        foreach (var item in menu.Items)
        {
            if (item is MenuItem { Tag: string contentId } panelItem)
                panelItem.IsChecked = _dock.IsShown(contentId);
        }
    }

    private void OnTogglePanel(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string contentId } item)
            _dock.SetShown(contentId, item.IsChecked);
    }

    private void OnResetLayout(object sender, RoutedEventArgs e)
    {
        _dock.Reset();
        ApplyProjectPanels();
    }
}
