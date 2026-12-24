#nullable enable

using CommunityToolkit.Mvvm.Input;
using System;
using System.Linq;
using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using WadTool.Services;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>Playback, sound preview and frame navigation.</summary>
public partial class AnimationEditorWindowViewModel
{
    // ---- Transport toggles ----

    partial void OnChainPlaybackChanged(bool value)
    {
        Configuration.AnimationEditor_ChainPlayback = value;

        // Translate global event.
        if (_allowUpdate)
            _editor.PlaybackToggled(IsPlaying, value);
    }

    [RelayCommand]
    private void Play()
    {
        if (_playTimer is null || _panel is null || _timeline is null) return;

        IsPlaying = !IsPlaying;
        if (IsPlaying)
        {
            _playNextTick = _playClock.Elapsed + PlayStep;
            _playTimer.Start();
            if (_editor.CurrentAnim?.WadAnimation is not null)
            {
                _chainedInitialAnim = _editor.CurrentAnim.Index;
                _chainedInitialCursorPos = _timeline.Value;
                _chainedInitialSelection = _timeline.Selection;
                if (_editor.CurrentAnim.WadAnimation.KeyFrames.Count > 1)
                    Timeline.GameFrame = _timeline.Value * _editor.CurrentAnim.WadAnimation.FrameRate;
            }
        }
        else
        {
            _playTimer.Stop();
            if (Configuration.AnimationEditor_ChainPlayback &&
                Configuration.AnimationEditor_RewindAfterChainPlayback)
            {
                var origNode = _editor.Animations.FirstOrDefault(item => item.Index == _chainedInitialAnim);
                if (origNode is not null && origNode != _editor.CurrentAnim)
                {
                    if (!SelectAnimByIndex(_chainedInitialAnim))
                        SelectAnimation(origNode);
                    else
                    {
                        _timeline.Value = _chainedInitialCursorPos;
                        _timeline.SelectionStart = _chainedInitialSelection.X;
                        _timeline.SelectionEnd = _chainedInitialSelection.Y;
                    }
                }
                else if (origNode == _editor.CurrentAnim &&
                         _editor.CurrentAnim.WadAnimation.NextFrame >= (_editor.GetRealNumberOfFrames() - 1) &&
                         _editor.GetRealFrameNumber() >= _editor.CurrentAnim.WadAnimation.NextFrame)
                    _timeline.Value = _chainedInitialCursorPos;
            }

            _blendState.Clear();
            _panel.DisablePicking = false;
        }

        _panel.GridPosition = System.Numerics.Vector3.Zero;
        _panel.Invalidate();
        _editor.PlaybackToggled(IsPlaying, Configuration.AnimationEditor_ChainPlayback);
    }

    private bool SelectAnimByIndex(int index)
    {
        var item = Animations.FirstOrDefault(a => a.Node.Index == index);

        if (item is null)
        {
            // Animation is hidden by the list filter, so jump to it directly.
            var node = _editor.Animations.FirstOrDefault(a => a.Index == index);

            if (node is null)
                return false;

            SelectedAnim = null;
            SelectAnimation(node);
            return true;
        }

        if (!ReferenceEquals(item, SelectedAnim))
            SelectedAnim = item;

        return true;
    }

    private static readonly TimeSpan PlayStep = TimeSpan.FromMilliseconds(30);
    private const int MaxCatchUpSteps = 3;

    /// <summary>
    /// Advances playback by whole 30 ms steps of the wall clock. Ticks delayed by camera dragging or heavy rendering are made up
    /// for, so the playback speed does not depend on how busy the dispatcher is.
    /// </summary>
    private void OnPlayTimerTick()
    {
        var now = _playClock.Elapsed;
        var steps = 0;

        while (now >= _playNextTick && steps < MaxCatchUpSteps && IsPlaying)
        {
            _playNextTick += PlayStep;
            steps++;

            // An animation switch is much heavier than a normal tick. Do not make up for it with a burst of
            // ticks, which would look like a freeze followed by a jump.
            if (OnPlayTick())
            {
                _playNextTick = _playClock.Elapsed + PlayStep;
                return;
            }
        }

        // After a long stall, drop the backlog instead of fast-forwarding through it.
        if (now >= _playNextTick)
            _playNextTick = now + PlayStep;
    }

    /// <summary>Advances playback by one step. Returns true when the step switched to another animation.</summary>
    private bool OnPlayTick()
    {
        if (_panel is null || _timeline is null ||
            _editor.CurrentAnim?.WadAnimation is null || _editor.CurrentAnim.DirectXAnimation.KeyFrames.Count < 1)
            return false;

        var switchedAnimation = false;

        int realFrameNumber = _editor.GetRealNumberOfFrames();
        int realRangeNumber = _editor.CurrentAnim.WadAnimation.EndFrame > realFrameNumber - 1 ? realFrameNumber : _editor.CurrentAnim.WadAnimation.EndFrame + 1;

        Timeline.GameFrame++;

        var nextIndex = _editor.CurrentAnim.WadAnimation.NextAnimation;
        var nextFrame = _editor.CurrentAnim.WadAnimation.NextFrame;
        var nextRange = new TombLib.VectorInt2(realRangeNumber);

        bool chain = Configuration.AnimationEditor_ChainPlayback;

        if (chain && _chainedIncomingAnimation >= 0)
        {
            if (_chainedIncomingAnimation < _editor.Animations.Count &&
                _chainedIncomingFrame >= 0 &&
                _chainedIncomingFrame < _editor.GetRealNumberOfFrames(_chainedIncomingAnimation) &&
                _chainedIncomingFrameRange.X >= 0 &&
                _chainedIncomingFrameRange.Y >= _chainedIncomingFrameRange.X &&
                _chainedIncomingFrameRange.Y <= realFrameNumber)
            {
                nextIndex = (ushort)_chainedIncomingAnimation;
                nextFrame = (ushort)_chainedIncomingFrame;
                nextRange = _chainedIncomingFrameRange;
            }
            else
            {
                _context.ShowPopup(AnimationEditorContext.Localize("MsgPendingStateChangeBad", _chainedIncomingAnimation), PopupType.Error);
                _chainedIncomingAnimation = -1;
                _blendState.ClearPendingBlend();
            }
        }

        if (Timeline.GameFrame >= nextRange.X && Timeline.GameFrame <= nextRange.Y)
        {
            if (chain)
            {
                bool blendStarted = _blendState.TryBegin(_editor.CurrentAnim, Timeline.GameFrame, Configuration.AnimationEditor_SmoothAnimation);
                _panel.DisablePicking = blendStarted;
                _chainedIncomingAnimation = -1;

                var nextNode = _editor.Animations.FirstOrDefault(item => item.Index == nextIndex);
                if (nextNode is not null)
                {
                    if (Configuration.AnimationEditor_ScrollGrid && _editor.CurrentAnim.WadAnimation.AnimCommands.Count > 0 &&
                        _editor.CurrentAnim.WadAnimation.AnimCommands.Any(cmd => cmd.Type == WadAnimCommandType.SetPosition))
                        _chainedSetPosRecoveryCount = 0;

                    _editor.CurrentAnim.WadAnimation.AnimCommands
                        .Where(cmd => cmd.Type == WadAnimCommandType.SetPosition)
                        .ToList()
                        .ForEach(cmd => _panel.GridPosition += new System.Numerics.Vector3(cmd.Parameter1, cmd.Parameter2, cmd.Parameter3));

                    if (nextNode != _editor.CurrentAnim)
                    {
                        SelectAnimByIndex(nextIndex);
                        switchedAnimation = true;
                    }

                    var maxFrameNumber = _editor.GetRealNumberOfFrames(nextIndex);
                    if (nextFrame >= maxFrameNumber)
                    {
                        Timeline.GameFrame = 0;
                        _context.ShowPopup(AnimationEditorContext.Localize("MsgNoFrameInAnimation", nextFrame, nextIndex), PopupType.Warning);
                    }
                    else
                        Timeline.GameFrame = nextFrame;

                    if (switchedAnimation)
                        Timeline.MoveToGameFrame();
                }
                else
                    _context.ShowPopup(AnimationEditorContext.Localize("MsgChainBroken", nextIndex), PopupType.Warning);
            }
            else
                Timeline.GameFrame = 0;
        }

        if (Configuration.AnimationEditor_ScrollGrid)
        {
            if (!chain && Timeline.GameFrame >= (realRangeNumber - 1) &&
                _editor.CurrentAnim.WadAnimation.NextAnimation != _editor.CurrentAnim.Index)
                _panel.GridPosition = System.Numerics.Vector3.Zero;

            var startVel = new Vector3(_editor.CurrentAnim.WadAnimation.StartLateralVelocity, 0.0f, _editor.CurrentAnim.WadAnimation.StartVelocity);
            var endVel = new Vector3(_editor.CurrentAnim.WadAnimation.EndLateralVelocity, 0.0f, _editor.CurrentAnim.WadAnimation.EndVelocity);

            if (_editor.Moveable.Id.TypeId == 0)
            {
                startVel = GetPreviewVelocity(startVel);
                endVel = GetPreviewVelocity(endVel);
            }

            var shiftX = AnimationVelocity.AtFrame(startVel, endVel, Timeline.GameFrame, realRangeNumber);
            _panel.GridPosition += shiftX;

            if (Configuration.AnimationEditor_RecoverGridAfterPositionChange)
            {
                if (_panel.GridPosition.Y != 0 &&
                    !_editor.CurrentAnim.WadAnimation.AnimCommands.Any(cmd => cmd.Type == WadAnimCommandType.SetPosition) &&
                    _editor.CurrentAnim.WadAnimation.NextAnimation == _editor.CurrentAnim.Index)
                    _chainedSetPosRecoveryCount++;
                else
                    _chainedSetPosRecoveryCount = 0;

                if (_chainedSetPosRecoveryCount >= _gridRecoveryWaitInterval)
                {
                    _gridRecoveryCount += _gridRecoveryStep;
                    var shiftY = new System.Numerics.Vector3(_panel.GridPosition.X, 0.0f, _panel.GridPosition.Z);
                    if (_gridRecoveryCount < 1.0f)
                        shiftY.Y = (float)TombLib.MathC.SmoothStep(_panel.GridPosition.Y, 0.0f, _gridRecoveryCount);
                    else { _gridRecoveryCount = 0.0f; _chainedSetPosRecoveryCount = 0; }
                    _panel.GridPosition = shiftY;
                }
            }
        }

        byte frameRate = _editor.CurrentAnim.WadAnimation.FrameRate == 0 ? (byte)1 : _editor.CurrentAnim.WadAnimation.FrameRate;
        bool isKeyFrame = Timeline.GameFrame % frameRate == 0;

        if (isKeyFrame)
        {
            int newFrameNumber = (int)Math.Round((double)(Timeline.GameFrame / frameRate));
            _timeline.Value = newFrameNumber > _timeline.Maximum ? 0 : newFrameNumber;
        }
        else if (Configuration.AnimationEditor_SmoothAnimation)
        {
            float k = (float)Timeline.GameFrame / frameRate;
            k = Timeline.GameFrame == realFrameNumber - 1 ? 1.0f : k - (float)Math.Floor(k);
            Timeline.SelectFrame(k);
        }

        if (_blendState.IsActive)
        {
            _blendState.BuildPose(_panel.Model, _editor.CurrentAnim, Timeline.GameFrame, Configuration.AnimationEditor_SmoothAnimation);
            _panel.Invalidate();
            if (!_blendState.Advance())
                _panel.DisablePicking = false;
        }

        Timeline.UpdateStatus();
        return switchedAnimation;
    }

    private Vector3 GetPreviewVelocity(Vector3 velocity) => _editor.CurrentAnim.WadAnimation.StateId switch
    {
        var state when EngineSpec.OfOrUnknown(_editor.Wad.GameVersion).Wads.BackwardStates.Contains(state) => new Vector3(velocity.X, velocity.Y, -velocity.Z),
        21 or 26 or 31 or 49 or 60 or 78 => new Vector3(velocity.Z, 0.0f, velocity.X),
        22 or 27 or 30 or 48 or 58 or 77 => new Vector3(-velocity.Z, 0.0f, -velocity.X),
        _ => velocity
    };

    /// <summary>Clears the mesh, bone list and timeline selections (Escape).</summary>
    public void ClearSelections()
    {
        if (_panel is not null)
        {
            _panel.SelectedMesh = null;
            KeyFrame.Read();
            _panel.Invalidate();
        }

        Skeleton.SelectedBoneItem = null;
        _timeline?.ResetSelection();
    }
}
