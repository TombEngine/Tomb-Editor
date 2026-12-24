#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using TombLib;
using TombLib.Graphics;
using TombLib.Types;
using TombLib.Utils;
using TombLib.Wad.Catalog;
using WadTool.Controls;
using WadTool.Features.Dialogs.AnimEditor.UndoSteps;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>The parameters of the current animation: its name, state, numbers, blend and root motion. The changes of one field are one undo step until the edit of the field ends.</summary>
public sealed partial class AnimationEditorParameters : ObservableObject
{
    private readonly AnimationEditorContext _context;

    private BezierCurveEditor? _curveEditor;

    // Whether the fields are read from the animation, which changes nothing of it.
    private bool _isReading;

    [ObservableProperty] private string _animName = string.Empty;
    [ObservableProperty] private double _frameRate;
    [ObservableProperty] private double _endFrame;
    [ObservableProperty] private double _nextAnimation;
    [ObservableProperty] private double _nextFrame;
    [ObservableProperty] private double _startVertVel;
    [ObservableProperty] private double _endVertVel;
    [ObservableProperty] private double _startHorVel;
    [ObservableProperty] private double _endHorVel;
    [ObservableProperty] private double _blendFrameCount;
    [ObservableProperty] private int _blendPresetIndex = -1;
    [ObservableProperty] private string _stateIdText = string.Empty;
    [ObservableProperty] private string _stateIdToolTip = string.Empty;
    [ObservableProperty] private string? _selectedStateName;
    [ObservableProperty] private bool _rootPosX, _rootPosY, _rootPosZ, _rootRotX, _rootRotY, _rootRotZ;

    /// <summary>Initializes the parameters of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    internal AnimationEditorParameters(AnimationEditorContext context)
    {
        _context = context;

        for (uint i = 0; i < AnimationListFilter.MaxStateId; i++)
        {
            string name = GetStateName(i);

            if (!name.Contains("Unknown"))
            {
                StateNames.Add(name);
                StateNameChoices.Add(name);
            }
        }
    }

    /// <summary>Raised after the user renamed the current animation.</summary>
    public event Action? Renamed;

    /// <summary>Gets the known state names of the edited moveable, used for the State field suggestions.</summary>
    public List<string> StateNames { get; } = [];

    /// <summary>Gets the known state names for the State drop-down, whose list is its own: the suggestion box filters the shared default view of <see cref="StateNames"/>.</summary>
    public List<string> StateNameChoices { get; } = [];

    private AnimationEditor Editor => _context.Editor;

    /// <summary>Attaches the editor of the blend curve.</summary>
    /// <param name="curveEditor">The editor of the curve.</param>
    public void Attach(BezierCurveEditor curveEditor)
        => _curveEditor = curveEditor;

    /// <summary>Reads the fields from an animation.</summary>
    /// <param name="node">The animation, or <see langword="null"/> when there is none any more. The fields stay as they are then.</param>
    public void Read(AnimationNode? node)
    {
        if (node is null)
        {
            // The curve of an animation that is gone must not change any more.
            if (_curveEditor is not null)
                _curveEditor.Value = BezierCurve2.Linear.Clone();

            return;
        }

        var animation = node.WadAnimation;

        _isReading = true;
        AnimName = animation.Name;
        FrameRate = animation.FrameRate;
        EndFrame = animation.EndFrame;
        NextAnimation = animation.NextAnimation;
        NextFrame = animation.NextFrame;
        StartVertVel = animation.StartVelocity;
        EndVertVel = animation.EndVelocity;
        StartHorVel = animation.StartLateralVelocity;
        EndHorVel = animation.EndLateralVelocity;
        BlendFrameCount = animation.BlendFrameCount;
        StateIdText = GetStateText(animation.StateId);
        StateIdToolTip = "State ID = " + animation.StateId;

        if (_curveEditor is not null)
            _curveEditor.Value = animation.BlendCurve;

        BlendPresetIndex = -1;
        RootPosX = animation.RootMotion.TranslationX;
        RootPosY = animation.RootMotion.TranslationY;
        RootPosZ = animation.RootMotion.TranslationZ;
        RootRotX = animation.RootMotion.RotationX;
        RootRotY = animation.RootMotion.RotationY;
        RootRotZ = animation.RootMotion.RotationZ;
        _isReading = false;
    }

    /// <summary>Reads the end frame of the current animation, which follows its key frames.</summary>
    public void ReadEndFrame()
    {
        bool wasReading = _isReading;

        _isReading = true;
        EndFrame = Editor.CurrentAnim.WadAnimation.EndFrame;
        _isReading = wasReading;
    }

    private bool CanEdit() => !_isReading && Editor.ValidAnimationAndFrames;

    // Called before a parameter of the animation changes. The changes of one field are one undo step until the edit of the field ends.
    private void PushUndoOnce([CallerMemberName] string field = "")
        => Editor.Edit.Push(field, () => new AnimationParametersUndoInstance(Editor, Editor.CurrentAnim));

    partial void OnAnimNameChanged(string value)
    {
        if (_isReading || Editor.CurrentAnim is null) return;
        var newName = value.Trim();
        if (string.IsNullOrEmpty(newName) || newName == Editor.CurrentAnim.WadAnimation.Name) return;
        PushUndoOnce();
        Editor.CurrentAnim.WadAnimation.Name = newName;
        Renamed?.Invoke();
    }

    partial void OnFrameRateChanged(double value)
    {
        if (!CanEdit() || (byte)value == Editor.CurrentAnim.WadAnimation.FrameRate) return;
        PushUndoOnce();
        byte rate = (byte)MathC.Clamp((float)value, 1, 255);
        _isReading = true;
        EndFrame = Math.Clamp(Math.Round(Editor.CurrentAnim.WadAnimation.EndFrame / (Editor.CurrentAnim.WadAnimation.FrameRate / (float)rate)), 0.0, 32767.0);
        _isReading = false;
        Editor.CurrentAnim.WadAnimation.FrameRate = rate;
        Editor.CurrentAnim.WadAnimation.EndFrame = (ushort)EndFrame;
        _context.Redraw();
    }

    partial void OnEndFrameChanged(double value)
    {
        if (!CanEdit() || (ushort)value == Editor.CurrentAnim.WadAnimation.EndFrame) return;
        PushUndoOnce();
        Editor.CurrentAnim.WadAnimation.EndFrame = (ushort)value;
        _context.Redraw();
    }

    partial void OnNextAnimationChanged(double value)
    {
        if (!CanEdit() || (ushort)value == Editor.CurrentAnim.WadAnimation.NextAnimation) return;
        PushUndoOnce();
        Editor.CurrentAnim.WadAnimation.NextAnimation = (ushort)value;
        _context.Redraw();
    }

    partial void OnNextFrameChanged(double value)
    {
        if (!CanEdit() || (ushort)value == Editor.CurrentAnim.WadAnimation.NextFrame) return;
        PushUndoOnce();
        Editor.CurrentAnim.WadAnimation.NextFrame = (ushort)value;
        _context.Redraw();
    }

    partial void OnStartVertVelChanged(double value) => SetVelocity(v => Editor.CurrentAnim.WadAnimation.StartVelocity = v, Editor.CurrentAnim?.WadAnimation.StartVelocity, value);
    partial void OnEndVertVelChanged(double value) => SetVelocity(v => Editor.CurrentAnim.WadAnimation.EndVelocity = v, Editor.CurrentAnim?.WadAnimation.EndVelocity, value);
    partial void OnStartHorVelChanged(double value) => SetVelocity(v => Editor.CurrentAnim.WadAnimation.StartLateralVelocity = v, Editor.CurrentAnim?.WadAnimation.StartLateralVelocity, value);
    partial void OnEndHorVelChanged(double value) => SetVelocity(v => Editor.CurrentAnim.WadAnimation.EndLateralVelocity = v, Editor.CurrentAnim?.WadAnimation.EndLateralVelocity, value);

    private void SetVelocity(Action<float> setter, float? current, double value, [CallerMemberName] string field = "")
    {
        if (!CanEdit() || current is null || Math.Abs(current.Value - (float)value) < 1e-6f) return;
        PushUndoOnce(field);
        setter((float)value);
        _context.Redraw();
    }

    partial void OnBlendFrameCountChanged(double value)
    {
        if (!CanEdit() || (ushort)value == Editor.CurrentAnim.WadAnimation.BlendFrameCount) return;
        PushUndoOnce();
        Editor.CurrentAnim.WadAnimation.BlendFrameCount = (ushort)value;
        _context.Redraw();
    }

    partial void OnStateIdTextChanged(string value)
    {
        if (_isReading)
            return;

        // The box gives its text when it is committed, so every state is a change of its own.
        Editor.Edit.End();
        ChangeState(value);
    }

    partial void OnSelectedStateNameChanged(string? value)
    {
        if (value is null || _isReading)
            return;

        Editor.Edit.End();
        ChangeState(value);
        SelectedStateName = null;
    }

    /// <summary>Moves the animation state to the previous or next known state name (wheel over the State list).</summary>
    public void StepState(int direction)
    {
        if (StateNames.Count == 0)
            return;

        var index = StateNames.IndexOf(StateIdText.Trim());
        var next = index < 0 ? (direction > 0 ? 0 : StateNames.Count - 1) : Math.Clamp(index + direction, 0, StateNames.Count - 1);

        if (next != index)
            ChangeState(StateNames[next]);
    }

    /// <summary>Decodes a state ID or state name typed into the State field, applies it and puts the state name back into the field.</summary>
    private void ChangeState(string input, [CallerMemberName] string field = "")
    {
        if (Editor.CurrentAnim is null)
            return;

        var decodeFailed = false;
        var oldValue = Editor.CurrentAnim.WadAnimation.StateId;

        // Try to identify if there was a string input.
        if (!ushort.TryParse(input, out var newValue))
        {
            var searchString = input.Trim();
            var possibleId = -1;

            for (int i = 0; i < 2; i++)
            {
                possibleId = TrCatalog.TryToGetStateID(Editor.Wad.GameVersion, Editor.Moveable.Id.TypeId, searchString);

                if (possibleId >= 0)
                    break;

                // Try to do one more pass with spaces replaced by underlines.
                searchString = searchString.Replace(' ', '_');
            }

            if (possibleId >= 0)
            {
                newValue = (ushort)possibleId;
            }
            else
            {
                _context.ShowPopup(AnimationEditorContext.Localize("MsgStateIdNotFound"), PopupType.Error);
                decodeFailed = true;
                newValue = oldValue;
            }
        }

        // Restore state name to the field, if possible.
        if (newValue != ushort.MaxValue)
        {
            _isReading = true;
            StateIdText = GetStateText(newValue);
            _isReading = false;
        }

        // Add the numerical ID as a tooltip.
        if (!decodeFailed)
            StateIdToolTip = "State ID = " + newValue;

        // Don't update if not changed or parse failed.
        if (oldValue == newValue || newValue == ushort.MaxValue)
            return;

        PushUndoOnce(field);
        Editor.CurrentAnim.WadAnimation.StateId = newValue;
    }

    partial void OnRootPosXChanged(bool value) => ApplyRootMotion();
    partial void OnRootPosYChanged(bool value) => ApplyRootMotion();
    partial void OnRootPosZChanged(bool value) => ApplyRootMotion();
    partial void OnRootRotXChanged(bool value) => ApplyRootMotion();
    partial void OnRootRotYChanged(bool value) => ApplyRootMotion();
    partial void OnRootRotZChanged(bool value) => ApplyRootMotion();

    private void ApplyRootMotion()
    {
        if (_isReading || Editor.CurrentAnim is null) return;

        // Every click is a change of its own.
        Editor.Edit.End();
        PushUndoOnce();
        var rootMotion = Editor.CurrentAnim.WadAnimation.RootMotion;
        rootMotion.TranslationX = RootPosX;
        rootMotion.TranslationY = RootPosY;
        rootMotion.TranslationZ = RootPosZ;
        rootMotion.RotationX = RootRotX;
        rootMotion.RotationY = RootRotY;
        rootMotion.RotationZ = RootRotZ;
        Editor.CurrentAnim.WadAnimation.RootMotion = rootMotion;
    }

    partial void OnBlendPresetIndexChanged(int value)
    {
        if (_curveEditor is null || value < 0 || Editor.CurrentAnim is null) return;

        BezierCurve2 preset = value switch
        {
            0 => BezierCurve2.Linear,
            1 => BezierCurve2.EaseIn,
            2 => BezierCurve2.EaseOut,
            _ => BezierCurve2.EaseInOut
        };

        if (_curveEditor.Value == preset) return;

        Editor.Edit.End();
        PushUndoOnce();
        _curveEditor.Value.Set(preset);
        _curveEditor.UpdateUI();
    }

    /// <summary>Called by the window before the blend-curve editor changes the curve, which it shares with the animation.</summary>
    public void OnBlendCurveChanging()
    {
        if (Editor.CurrentAnim is not null)
            PushUndoOnce();
    }

    /// <summary>Called by the window when the blend-curve editor value changes; the preset combo is reset.</summary>
    public void OnBlendCurveEdited()
    {
        if (_isReading)
            return;

        _isReading = true;
        BlendPresetIndex = -1;
        _isReading = false;
    }

    private string GetStateName(uint state)
        => TrCatalog.GetStateName(Editor.Wad.GameVersion, Editor.Moveable.Id.TypeId, state);

    // The state name shown in the State field, or the raw number if the state has no known name.
    private string GetStateText(int state)
    {
        string name = GetStateName((uint)state);

        return StateNames.Contains(name) ? name : state.ToString();
    }
}
