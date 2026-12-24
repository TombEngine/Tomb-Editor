#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Windows.Threading;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.CustomControls;
using WadTool.Editors;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>The playback of the animation editor: its clock, the chain of the animations that it goes through with their blends, the grid that scrolls below them, and the place that it goes back to.</summary>
public sealed partial class AnimationEditorPlayback : ObservableObject
{
    private const int MaxCatchUpSteps = 3;
    private const int GridRecoveryWaitInterval = 30 * 2;
    private const float GridRecoveryStep = 1 / (30 * 0.5f);

    private static readonly TimeSpan s_playStep = TimeSpan.FromMilliseconds(30);

    private readonly AnimationEditorContext _context;
    private readonly AnimationEditorTimeline _timeline;
    private readonly AnimBlendPreviewState _blend;
    private readonly Stopwatch _playClock = Stopwatch.StartNew();

    private DispatcherTimer? _playTimer;
    private TimeSpan _playNextTick;

    // The state change that was played last, until the playback comes to its frames.
    private int _incomingAnimation = -1;
    private int _incomingFrame = -1;
    private VectorInt2 _incomingFrameRange = -VectorInt2.One;

    // Where the playback started, for the way back after a chain.
    private int _startAnimation;
    private int _startCursor;
    private VectorInt2 _startSelection;

    // The time that the grid is off the ground, and the way back to it from 0 to 1.
    private int _ticksOffTheGround;
    private float _gridRecovery;

    // Whether the switches are read from the configuration, which tells nobody.
    private bool _isReading;

    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private bool _chainPlayback;

    /// <summary>Initializes the playback of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    /// <param name="timeline">The timeline that the playback moves.</param>
    /// <param name="blend">The blend between two animations of a chain, which the key frame fields wait for.</param>
    internal AnimationEditorPlayback(AnimationEditorContext context, AnimationEditorTimeline timeline, AnimBlendPreviewState blend)
    {
        _context = context;
        _timeline = timeline;
        _blend = blend;
    }

    /// <summary>Gets or sets what shows the animation with a number, which the playback goes to in a chain and when it stops.</summary>
    internal Action<int>? ShowAnimation { get; set; }

    private AnimationEditor Editor => _context.Editor;

    /// <summary>Makes the timer of the playback.</summary>
    public void Attach()
    {
        _playTimer = new DispatcherTimer(DispatcherPriority.Input) { Interval = s_playStep };
        _playTimer.Tick += (_, _) => OnPlayTimerTick();
    }

    /// <summary>Stops the timer, when the window closes.</summary>
    public void StopTimer()
        => _playTimer?.Stop();

    /// <summary>Reads the switch of the chain from the configuration.</summary>
    public void ReadConfiguration()
    {
        _isReading = true;
        ChainPlayback = _context.Configuration.AnimationEditor_ChainPlayback;
        _isReading = false;
    }

    /// <summary>Makes the start of the current animation the place that the playback goes back to.</summary>
    public void RestartAtCurrentAnimation()
    {
        _startAnimation = Editor.CurrentAnim.Index;
        _startCursor = 0;
        _startSelection = new VectorInt2();

        if (_context.Panel is { } panel)
            panel.GridPosition = Vector3.Zero;
    }

    /// <summary>Lets the chain go on with a state change as soon as the playback comes to its frames.</summary>
    /// <param name="stateChange">The state change.</param>
    public void FollowStateChange(StateChangePlayedMessage stateChange)
    {
        if (_playTimer is not { IsEnabled: true } || !_context.Configuration.AnimationEditor_ChainPlayback)
            return;

        _incomingAnimation = stateChange.NextAnimation;
        _incomingFrame = stateChange.NextFrame;
        _incomingFrameRange = stateChange.FrameRange;
        _blend.SetPendingBlend(stateChange.BlendFrames, stateChange.BlendCurve);
    }

    partial void OnChainPlaybackChanged(bool value)
    {
        _context.Configuration.AnimationEditor_ChainPlayback = value;

        // Translate global event.
        if (!_isReading)
            Editor.PlaybackToggled(IsPlaying, value);
    }

    [RelayCommand]
    private void Play()
    {
        if (_playTimer is null || _context.Panel is not { } panel || _context.TrackBar is not { } trackBar)
            return;

        IsPlaying = !IsPlaying;

        if (IsPlaying)
        {
            _playNextTick = _playClock.Elapsed + s_playStep;
            _playTimer.Start();

            if (Editor.CurrentAnim?.WadAnimation is not null)
            {
                _startAnimation = Editor.CurrentAnim.Index;
                _startCursor = trackBar.Value;
                _startSelection = trackBar.Selection;

                if (Editor.CurrentAnim.WadAnimation.KeyFrames.Count > 1)
                    _timeline.GameFrame = trackBar.Value * Editor.CurrentAnim.WadAnimation.FrameRate;
            }
        }
        else
        {
            _playTimer.Stop();

            if (_context.Configuration.AnimationEditor_ChainPlayback && _context.Configuration.AnimationEditor_RewindAfterChainPlayback)
                GoBack(trackBar);

            _blend.Clear();
            panel.DisablePicking = false;
        }

        panel.GridPosition = Vector3.Zero;
        panel.Invalidate();
        Editor.PlaybackToggled(IsPlaying, _context.Configuration.AnimationEditor_ChainPlayback);
    }

    // Goes back to the place where a chain started.
    private void GoBack(AnimationTrackBar trackBar)
    {
        AnimationNode? start = Editor.Animations.FirstOrDefault(item => item.Index == _startAnimation);

        if (start is not null && start != Editor.CurrentAnim)
        {
            ShowAnimation?.Invoke(_startAnimation);
            trackBar.Value = _startCursor;
            trackBar.SelectionStart = _startSelection.X;
            trackBar.SelectionEnd = _startSelection.Y;
        }
        else if (start == Editor.CurrentAnim &&
                 Editor.CurrentAnim.WadAnimation.NextFrame >= (Editor.GetRealNumberOfFrames() - 1) &&
                 Editor.GetRealFrameNumber() >= Editor.CurrentAnim.WadAnimation.NextFrame)
        {
            trackBar.Value = _startCursor;
        }
    }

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
            _playNextTick += s_playStep;
            steps++;

            // An animation switch is much heavier than a normal tick. Do not make up for it with a burst of
            // ticks, which would look like a freeze followed by a jump.
            if (OnPlayTick())
            {
                _playNextTick = _playClock.Elapsed + s_playStep;
                return;
            }
        }

        // After a long stall, drop the backlog instead of fast-forwarding through it.
        if (now >= _playNextTick)
            _playNextTick = now + s_playStep;
    }

    /// <summary>Advances playback by one step. Returns true when the step switched to another animation.</summary>
    private bool OnPlayTick()
    {
        if (_context.Panel is not { } panel || _context.TrackBar is not { } trackBar ||
            Editor.CurrentAnim?.WadAnimation is null || Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count < 1)
            return false;

        var switchedAnimation = false;

        int realFrameNumber = Editor.GetRealNumberOfFrames();
        int realRangeNumber = Editor.CurrentAnim.WadAnimation.EndFrame > realFrameNumber - 1 ? realFrameNumber : Editor.CurrentAnim.WadAnimation.EndFrame + 1;

        _timeline.GameFrame++;

        var nextIndex = Editor.CurrentAnim.WadAnimation.NextAnimation;
        var nextFrame = Editor.CurrentAnim.WadAnimation.NextFrame;
        var nextRange = new VectorInt2(realRangeNumber);

        bool chain = _context.Configuration.AnimationEditor_ChainPlayback;

        if (chain && _incomingAnimation >= 0)
        {
            if (_incomingAnimation < Editor.Animations.Count &&
                _incomingFrame >= 0 &&
                _incomingFrame < Editor.GetRealNumberOfFrames(_incomingAnimation) &&
                _incomingFrameRange.X >= 0 &&
                _incomingFrameRange.Y >= _incomingFrameRange.X &&
                _incomingFrameRange.Y <= realFrameNumber)
            {
                nextIndex = (ushort)_incomingAnimation;
                nextFrame = (ushort)_incomingFrame;
                nextRange = _incomingFrameRange;
            }
            else
            {
                _context.ShowPopup(AnimationEditorContext.Localize("MsgPendingStateChangeBad", _incomingAnimation), PopupType.Error);
                _incomingAnimation = -1;
                _blend.ClearPendingBlend();
            }
        }

        if (_timeline.GameFrame >= nextRange.X && _timeline.GameFrame <= nextRange.Y)
        {
            if (chain)
            {
                bool blendStarted = _blend.TryBegin(Editor.CurrentAnim, _timeline.GameFrame, _context.Configuration.AnimationEditor_SmoothAnimation);
                panel.DisablePicking = blendStarted;
                _incomingAnimation = -1;

                var nextNode = Editor.Animations.FirstOrDefault(item => item.Index == nextIndex);
                if (nextNode is not null)
                {
                    if (_context.Configuration.AnimationEditor_ScrollGrid && Editor.CurrentAnim.WadAnimation.AnimCommands.Count > 0 &&
                        Editor.CurrentAnim.WadAnimation.AnimCommands.Any(cmd => cmd.Type == WadAnimCommandType.SetPosition))
                        _ticksOffTheGround = 0;

                    Editor.CurrentAnim.WadAnimation.AnimCommands
                        .Where(cmd => cmd.Type == WadAnimCommandType.SetPosition)
                        .ToList()
                        .ForEach(cmd => panel.GridPosition += new Vector3(cmd.Parameter1, cmd.Parameter2, cmd.Parameter3));

                    if (nextNode != Editor.CurrentAnim)
                    {
                        ShowAnimation?.Invoke(nextIndex);
                        switchedAnimation = true;
                    }

                    var maxFrameNumber = Editor.GetRealNumberOfFrames(nextIndex);
                    if (nextFrame >= maxFrameNumber)
                    {
                        _timeline.GameFrame = 0;
                        _context.ShowPopup(AnimationEditorContext.Localize("MsgNoFrameInAnimation", nextFrame, nextIndex), PopupType.Warning);
                    }
                    else
                        _timeline.GameFrame = nextFrame;

                    if (switchedAnimation)
                        _timeline.MoveToGameFrame();
                }
                else
                    _context.ShowPopup(AnimationEditorContext.Localize("MsgChainBroken", nextIndex), PopupType.Warning);
            }
            else
                _timeline.GameFrame = 0;
        }

        if (_context.Configuration.AnimationEditor_ScrollGrid)
        {
            if (!chain && _timeline.GameFrame >= (realRangeNumber - 1) &&
                Editor.CurrentAnim.WadAnimation.NextAnimation != Editor.CurrentAnim.Index)
                panel.GridPosition = Vector3.Zero;

            var startVel = new Vector3(Editor.CurrentAnim.WadAnimation.StartLateralVelocity, 0.0f, Editor.CurrentAnim.WadAnimation.StartVelocity);
            var endVel = new Vector3(Editor.CurrentAnim.WadAnimation.EndLateralVelocity, 0.0f, Editor.CurrentAnim.WadAnimation.EndVelocity);

            if (Editor.Moveable.Id.TypeId == 0)
            {
                startVel = GetPreviewVelocity(startVel);
                endVel = GetPreviewVelocity(endVel);
            }

            var shiftX = AnimationVelocity.AtFrame(startVel, endVel, _timeline.GameFrame, realRangeNumber);
            panel.GridPosition += shiftX;

            if (_context.Configuration.AnimationEditor_RecoverGridAfterPositionChange)
            {
                if (panel.GridPosition.Y != 0 &&
                    !Editor.CurrentAnim.WadAnimation.AnimCommands.Any(cmd => cmd.Type == WadAnimCommandType.SetPosition) &&
                    Editor.CurrentAnim.WadAnimation.NextAnimation == Editor.CurrentAnim.Index)
                    _ticksOffTheGround++;
                else
                    _ticksOffTheGround = 0;

                if (_ticksOffTheGround >= GridRecoveryWaitInterval)
                {
                    _gridRecovery += GridRecoveryStep;
                    var shiftY = new Vector3(panel.GridPosition.X, 0.0f, panel.GridPosition.Z);
                    if (_gridRecovery < 1.0f)
                        shiftY.Y = (float)MathC.SmoothStep(panel.GridPosition.Y, 0.0f, _gridRecovery);
                    else { _gridRecovery = 0.0f; _ticksOffTheGround = 0; }
                    panel.GridPosition = shiftY;
                }
            }
        }

        byte frameRate = Editor.CurrentAnim.WadAnimation.FrameRate == 0 ? (byte)1 : Editor.CurrentAnim.WadAnimation.FrameRate;
        bool isKeyFrame = _timeline.GameFrame % frameRate == 0;

        if (isKeyFrame)
        {
            int newFrameNumber = (int)Math.Round((double)(_timeline.GameFrame / frameRate));
            trackBar.Value = newFrameNumber > trackBar.Maximum ? 0 : newFrameNumber;
        }
        else if (_context.Configuration.AnimationEditor_SmoothAnimation)
        {
            float k = (float)_timeline.GameFrame / frameRate;
            k = _timeline.GameFrame == realFrameNumber - 1 ? 1.0f : k - (float)Math.Floor(k);
            _timeline.SelectFrame(k);
        }

        if (_blend.IsActive)
        {
            _blend.BuildPose(panel.Model, Editor.CurrentAnim, _timeline.GameFrame, _context.Configuration.AnimationEditor_SmoothAnimation);
            panel.Invalidate();
            if (!_blend.Advance())
                panel.DisablePicking = false;
        }

        _timeline.UpdateStatus();
        return switchedAnimation;
    }

    private Vector3 GetPreviewVelocity(Vector3 velocity) => Editor.CurrentAnim.WadAnimation.StateId switch
    {
        var state when EngineSpec.OfOrUnknown(Editor.Wad.GameVersion).Wads.BackwardStates.Contains(state) => new Vector3(velocity.X, velocity.Y, -velocity.Z),
        21 or 26 or 31 or 49 or 60 or 78 => new Vector3(velocity.Z, 0.0f, velocity.X),
        22 or 27 or 30 or 48 or 58 or 77 => new Vector3(-velocity.Z, 0.0f, -velocity.X),
        _ => velocity
    };
}
