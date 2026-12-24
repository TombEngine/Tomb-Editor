#nullable enable

using DarkUI.WPF.AvalonDock;
using DarkUI.WPF.Extensions;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using TombLib.WPF.CustomControls;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Input;
using WadTool.Controls;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>Native WPF AnimationEditor view with a Direct3D viewport and MVVM editing tools.</summary>
public partial class AnimationEditorWindow : DialogView
{
    private readonly PanelRenderingAnimationEditor _panel;
    private readonly AnimationTrackBar _timeline;
    private readonly BezierCurveEditor _bezier;
    private readonly DockLayoutHelper _dock;
    private readonly DockFlyoutSizingAttachment _flyoutSizing;
    private AnimationEditorWindowViewModel? _vm;

    public AnimationEditorWindow()
    {
        InitializeComponent();

        _panel = new PanelRenderingAnimationEditor();
        _timeline = timelinePanel.Track;
        _bezier = blendingPanel.Curve;
        _dock = new DockLayoutHelper(dockManager);
        _dock.CaptureDefault();
        _ = DockMinimumSizes.Attach(dockManager);
        _flyoutSizing = DockFlyoutSizing.Attach(dockManager, overrides: static anchorable => DockMinimumSizes.GetFlyoutMinimum(anchorable));

        _bezier.ValueChanging += OnBezierValueChanging;
        _bezier.ValueChanged += OnBezierValueChanged;
        _bezier.DragEnded += OnBezierDragEnded;
        _panel.PointerEntered += OnPanelPointerEntered;
        _panel.PointerDragged += OnPanelPointerDragged;

        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) =>
        {
            panelRenderingHost.Child ??= _panel;

            if (_vm is not null)
                TombLib.WPF.WindowConfiguration.ConfigureWindow(this, _vm.Configuration, key: "FormAnimationEditor");
        };
        Closed += OnClosed;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_vm is not null)
            _vm.ListTools.NameFocusRequested -= OnNameFocusRequested;

        _vm = e.NewValue as AnimationEditorWindowViewModel;

        if (_vm is null)
            return;

        _vm.ListTools.NameFocusRequested += OnNameFocusRequested;
        _vm.AttachControls(_panel, _timeline, _bezier);
        RestoreDockLayout();
    }

    private void OnNameFocusRequested(object? sender, EventArgs e) => currentAnimationPanel.FocusName();

    /// <summary>
    /// Keyboard shortcuts of the window, mapped to the existing commands. They are ignored while a text
    /// input has focus.
    /// </summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        if (e.Handled || _vm is null)
            return;

        bool control = Keyboard.Modifiers == ModifierKeys.Control;
        bool none = Keyboard.Modifiers == ModifierKeys.None;
        bool textInput = Keyboard.FocusedElement is TextBoxBase or ComboBox || KeyboardInput.IsListKey(Keyboard.FocusedElement as DependencyObject, e.Key, Keyboard.Modifiers);

        // Text inputs keep plain keys and Ctrl+A/X/C/V; the other Ctrl shortcuts stay global.
        if (textInput && !(control && e.Key is Key.S or Key.Z or Key.Y or Key.I))
            return;

        // The arrow keys move through the list that has the focus.
        if (e.Key is Key.Up or Key.Down && IsInList(Keyboard.FocusedElement as DependencyObject))
            return;

        if (HandleSelectionKey(e, control, none))
            return;

        ICommand? command = e.Key switch
        {
            Key.Z when control => _vm.UndoCommand,
            Key.Y when control => _vm.RedoCommand,
            Key.S when control => _vm.SaveCommand,
            Key.I when control => _vm.FrameTools.InterpolateCommand,
            Key.X when control => _vm.FrameTools.CutFrameCommand,
            Key.C when control => _vm.FrameTools.CopyFrameCommand,
            Key.V when control => _vm.FrameTools.PasteFrameCommand,
            Key.Space when none => _vm.Playback.PlayCommand,
            Key.Up when none => _vm.Timeline.GotoStartCommand,
            Key.Down when none => _vm.Timeline.GotoEndCommand,
            Key.Delete when none => _vm.FrameTools.DeleteFrameCommand,
            _ => null
        };

        if (command is null)
            return;

        // A shortcut that works in a text input too acts on the number that is typed there, which can be the only thing to save or to undo.
        TypedNumber.Commit();

        if (!command.CanExecute(null))
            return;

        command.Execute(null);
        e.Handled = true;
    }

    private static bool IsInList(DependencyObject? element)
        => element?.FindAncestorOrSelf<ListBox>() is not null || element?.FindAncestorOrSelf<DataGrid>() is not null;

    private bool HandleSelectionKey(KeyEventArgs e, bool control, bool none)
    {
        if (_vm is null)
            return false;

        switch (e.Key)
        {
            case Key.Left when none:
                _vm.Timeline.StepFrameLooping(false);
                break;

            case Key.Right when none:
                _vm.Timeline.StepFrameLooping(true);
                break;

            case Key.I when none:
                _vm.Timeline.MarkSelection(true);
                break;

            case Key.O when none:
                _vm.Timeline.MarkSelection(false);
                break;

            case Key.A when control:
                _vm.Timeline.SelectAllCommand.Execute(null);
                break;

            case Key.Escape when none:
                _vm.ClearSelections();
                break;

            default:
                return false;
        }

        e.Handled = true;
        return true;
    }

    private void OnBezierValueChanging(object? sender, EventArgs e) => _vm?.Parameters.OnBlendCurveChanging();

    private void OnBezierDragEnded(object? sender, EventArgs e) => _vm?.ResetUndoCoalescing();

    private void OnBezierValueChanged(object? sender, EventArgs e) => _vm?.Parameters.OnBlendCurveEdited();

    private void OnPanelPointerEntered(object? sender, EventArgs e) => _vm?.ResetUndoCoalescing();

    private void OnPanelPointerDragged(object? sender, EventArgs e) => _vm?.KeyFrame.Read();

    private void OnClosed(object? sender, EventArgs e)
    {
        _flyoutSizing.Dispose();

        if (_vm is not null)
        {
            _vm.Configuration.AnimationEditor_DockLayout = _dock.Serialize();
            _vm.Configuration.AnimationEditor_DockLayoutVersion = DockLayoutVersion;
        }

        _panel.Dispose();

        _bezier.ValueChanging -= OnBezierValueChanging;
        _bezier.ValueChanged -= OnBezierValueChanged;
        _bezier.DragEnded -= OnBezierDragEnded;
        _panel.PointerEntered -= OnPanelPointerEntered;
        _panel.PointerDragged -= OnPanelPointerDragged;
        _vm?.Detach();
    }
}
