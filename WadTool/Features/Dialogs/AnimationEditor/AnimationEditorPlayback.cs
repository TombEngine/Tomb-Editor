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
using WadTool.Controls;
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

        // The user can delete the animation, or all of them, while the chain plays.
        if (start is null)
            return;

        if (start != Editor.CurrentAnim)
        {
            ShowAnimation?.Invoke(_startAnimation);
            trackBar.Value = _startCursor;
            trackBar.SelectionStart = _startSelection.X;
            trackBar.SelectionEnd = _startSelection.Y;
        }
        else if (Editor.CurrentAnim.WadAnimation.NextFrame >= (Editor.GetRealNumberOfFrames() - 1) &&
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
            Editor.CurrentAnim?.WadAnimation is not { } animation || Editor.CurrentAnim.DirectXAnimation.KeyFrames.Count < 1)
            return false;

        // The numbers of the animation that the step began with, also after a switch.
        int frameCount = Editor.GetRealNumberOfFrames();
        int end = animation.EndFrame > frameCount - 1 ? frameCount : animation.EndFrame + 1;
        bool isChain = _context.Configuration.AnimationEditor_ChainPlayback;
        bool hasSwitched = false;

        _timeline.GameFrame++;

        if (isChain)
            hasSwitched = FollowChain(panel, frameCount, end);
        else if (_timeline.GameFrame == end)
            _timeline.GameFrame = 0;

        if (_context.Configuration.AnimationEditor_ScrollGrid)
            ScrollGrid(panel, end, isChain);

        ShowFrame(trackBar, frameCount);

        if (_blend.IsActive)
        {
            _blend.BuildPose(panel.Model, Editor.CurrentAnim, _timeline.GameFrame, _context.Configuration.AnimationEditor_SmoothAnimation);
            panel.Invalidate();

            if (!_blend.Advance())
                panel.DisablePicking = false;
        }

        _timeline.UpdateStatus();
        return hasSwitched;
    }

    // Goes on with the state change that waits for its frames, or with the next animation at the end of the current one. Returns true for another animation.
    private bool FollowChain(PanelRenderingAnimationEditor panel, int frameCount, int end)
    {
        int nextAnimation = Editor.CurrentAnim.WadAnimation.NextAnimation;
        int nextFrame = Editor.CurrentAnim.WadAnimation.NextFrame;
        var range = new VectorInt2(end);

        if (IsIncomingStateChangeValid(frameCount))
        {
            nextAnimation = _incomingAnimation;
            nextFrame = _incomingFrame;
            range = _incomingFrameRange;
        }
        else if (_incomingAnimation >= 0)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgPendingStateChangeBad", _incomingAnimation), PopupType.Error);
            _incomingAnimation = -1;
            _blend.ClearPendingBlend();
        }

        if (_timeline.GameFrame < range.X || _timeline.GameFrame > range.Y)
            return false;

        panel.DisablePicking = _blend.TryBegin(Editor.CurrentAnim, _timeline.GameFrame, _context.Configuration.AnimationEditor_SmoothAnimation);
        _incomingAnimation = -1;

        return GoTo(panel, nextAnimation, nextFrame);
    }

    private bool IsIncomingStateChangeValid(int frameCount)
        => _incomingAnimation >= 0 &&
           _incomingAnimation < Editor.Animations.Count &&
           _incomingFrame >= 0 &&
           _incomingFrame < Editor.GetRealNumberOfFrames(_incomingAnimation) &&
           _incomingFrameRange.X >= 0 &&
           _incomingFrameRange.Y >= _incomingFrameRange.X &&
           _incomingFrameRange.Y <= frameCount;

    // Moves the grid as the current animation does at its end and goes to a frame of the next one, which can be the same animation again.
    private bool GoTo(PanelRenderingAnimationEditor panel, int index, int frame)
    {
        if (Editor.Animations.FirstOrDefault(item => item.Index == index) is not { } next)
        {
            _context.ShowPopup(AnimationEditorContext.Localize("MsgChainBroken", index), PopupType.Warning);
            return false;
        }

        foreach (WadAnimCommand command in Editor.CurrentAnim.WadAnimation.AnimCommands)
        {
            if (command.Type != WadAnimCommandType.SetPosition)
                continue;

            panel.GridPosition += new Vector3(command.Parameter1, command.Parameter2, command.Parameter3);

            if (_context.Configuration.AnimationEditor_ScrollGrid)
                _ticksOffTheGround = 0;
        }

        bool isAnother = next != Editor.CurrentAnim;

        if (isAnother)
            ShowAnimation?.Invoke(index);

        if (frame >= Editor.GetRealNumberOfFrames(index))
        {
            _timeline.GameFrame = 0;
            _context.ShowPopup(AnimationEditorContext.Localize("MsgNoFrameInAnimation", frame, index), PopupType.Warning);
        }
        else
        {
            _timeline.GameFrame = frame;
        }

        if (isAnother)
            _timeline.MoveToGameFrame();

        return isAnother;
    }

    private void ScrollGrid(PanelRenderingAnimationEditor panel, int end, bool isChain)
    {
        WadAnimation animation = Editor.CurrentAnim.WadAnimation;

        if (!isChain && _timeline.GameFrame >= end - 1 && animation.NextAnimation != Editor.CurrentAnim.Index)
            panel.GridPosition = Vector3.Zero;

        var startVelocity = new Vector3(animation.StartLateralVelocity, 0.0f, animation.StartVelocity);
        var endVelocity = new Vector3(animation.EndLateralVelocity, 0.0f, animation.EndVelocity);

        if (Editor.Moveable.Id.TypeId == 0)
        {
            startVelocity = GetPreviewVelocity(startVelocity);
            endVelocity = GetPreviewVelocity(endVelocity);
        }

        panel.GridPosition += AnimationVelocity.AtFrame(startVelocity, endVelocity, _timeline.GameFrame, end);

        if (_context.Configuration.AnimationEditor_RecoverGridAfterPositionChange)
            RecoverGrid(panel, animation);
    }

    // Brings the grid back below an animation that repeats, some time after a command moved it up or down.
    private void RecoverGrid(PanelRenderingAnimationEditor panel, WadAnimation animation)
    {
        bool staysOffTheGround = panel.GridPosition.Y != 0.0f &&
            !animation.AnimCommands.Exists(static command => command.Type == WadAnimCommandType.SetPosition) &&
            animation.NextAnimation == Editor.CurrentAnim.Index;

        _ticksOffTheGround = staysOffTheGround ? _ticksOffTheGround + 1 : 0;

        if (_ticksOffTheGround < GridRecoveryWaitInterval)
            return;

        float height = 0.0f;

        _gridRecovery += GridRecoveryStep;

        if (_gridRecovery < 1.0f)
        {
            height = (float)MathC.SmoothStep(panel.GridPosition.Y, 0.0f, _gridRecovery);
        }
        else
        {
            _gridRecovery = 0.0f;
            _ticksOffTheGround = 0;
        }

        panel.GridPosition = new Vector3(panel.GridPosition.X, height, panel.GridPosition.Z);
    }

    // Moves the cursor to a key frame, or shows the pose between two of them.
    private void ShowFrame(AnimationTrackBar trackBar, int frameCount)
    {
        int gameFrame = _timeline.GameFrame;
        int frameRate = Math.Max((int)Editor.CurrentAnim.WadAnimation.FrameRate, 1);

        if (gameFrame % frameRate == 0)
        {
            int keyFrame = gameFrame / frameRate;
            trackBar.Value = keyFrame > trackBar.Maximum ? 0 : keyFrame;
        }
        else if (_context.Configuration.AnimationEditor_SmoothAnimation)
        {
            float position = (float)gameFrame / frameRate;
            _timeline.SelectFrame(gameFrame == frameCount - 1 ? 1.0f : position - (float)Math.Floor(position));
        }
    }

    private Vector3 GetPreviewVelocity(Vector3 velocity) => Editor.CurrentAnim.WadAnimation.StateId switch
    {
        var state when EngineSpec.OfOrUnknown(Editor.Wad.GameVersion).Wads.BackwardStates.Contains(state) => new Vector3(velocity.X, velocity.Y, -velocity.Z),
        21 or 26 or 31 or 49 or 60 or 78 => new Vector3(velocity.Z, 0.0f, velocity.X),
        22 or 27 or 30 or 48 or 58 or 77 => new Vector3(-velocity.Z, 0.0f, -velocity.X),
        _ => velocity
    };
}
