#nullable enable

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF;
using TombLib.WPF.Input;
using WadTool.Features.Dialogs.AnimEditor;

namespace WadTool.Features.DockableViews.AnimationEditor;

/// <summary>Dockable editor of the name, state and timing of the current animation.</summary>
public partial class CurrentAnimationPanel : UserControl
{
    private readonly WheelStepCollector _stateSteps = new();

    public CurrentAnimationPanel()
    {
        InitializeComponent();

        TypedNumber.CommitWithoutKeyboard(this);
        AddHandler(Keyboard.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnParameterLostFocus), true);
        stateIdBox.AddHandler(KeyUpEvent, new KeyEventHandler(OnStateIdKeyUp), true);
        stateIdBox.AddHandler(LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnStateIdLostFocus), true);
    }

    private AnimationEditorWindowViewModel? ViewModel => DataContext as AnimationEditorWindowViewModel;

    /// <summary>Moves the keyboard focus to the animation name field.</summary>
    public void FocusName() => animationNameBox.Focus();

    private void OnParameterLostFocus(object sender, KeyboardFocusChangedEventArgs e) => PanelHelper.ResetUndoCoalescing(this);

    private void OnParameterKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            PanelHelper.ResetUndoCoalescing(this);
    }

    /// <summary>Enter accepts a suggestion and commits the typed state in one go.</summary>
    private void OnStateIdKeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            stateIdBox.CommitText();
    }

    /// <summary>WinForms commits the typed state when the field is left (Validated), not only on Enter.</summary>
    private void OnStateIdLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!stateIdBox.IsKeyboardFocusWithin)
            stateIdBox.CommitText();
    }

    // Like the WinForms combo box, the wheel over a closed State list steps through the known states.
    private void StateCombo_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (ViewModel is null || sender is not ComboBox { IsDropDownOpen: false })
            return;

        if (_stateSteps.Collect(e.Delta) is int step and not 0)
            ViewModel.StepState(-step);

        e.Handled = true;
    }
}
