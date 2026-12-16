#nullable enable

using System;
using System.Linq;
using System.Windows.Threading;
using TombLib.Input;
using TombLib.Utils;
using TombLib.WPF.Input;

namespace TombLib.WPF.Controls.Rendering;

/// <summary>Identifies camera and geometry transition modes.</summary>
public enum AnimationMode
{
    Idle,
    Spin,
    Snap,
    GhostBlockUnfold
}

/// <summary>Schedules camera movement on the WPF dispatcher and releases pending ticks on disposal.</summary>
public class MovementTimer : IDisposable
{
    private readonly DispatcherTimer _moveTimer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly float _moveAcceleration;
    private readonly EventHandler _moveEvent;
    private bool _disposed;

    private float _autoMoveStep = 0.0f;
    private float _autoMoveDuration = 1.0f;
    private bool _autoMoveFinished;
    private readonly TimeProvider _time;
    private long _autoMoveStart;
    private float _autoMoveCurrent = 0.0f;

    /// <summary>Gets the current eased progress or directional acceleration.</summary>
    public float MoveMultiplier { get; private set; }

    /// <summary>Gets the current directional movement key.</summary>
    public EditorKey MoveKey { get; private set; } = EditorKey.None;

    /// <summary>Gets the active transition mode.</summary>
    public AnimationMode Mode { get; private set; } = AnimationMode.Idle;

    /// <summary>Gets whether an automatic transition is in progress.</summary>
    public bool Animating => Mode > AnimationMode.Spin;

    /// <summary>Creates a movement timer on the current UI dispatcher.</summary>
    /// <param name="moveEvent">Runs on every tick.</param>
    /// <param name="moveAcceleration">How much a held direction key adds to the speed on every tick.</param>
    /// <param name="timeProvider">The clock of an automatic transition, or <see langword="null"/> for the system clock; a test gives it a clock it controls.</param>
    public MovementTimer(EventHandler moveEvent, float moveAcceleration = 0.02f, TimeProvider? timeProvider = null)
    {
        _time = timeProvider ?? TimeProvider.System;
        _moveTimer.Tick += UpdateTimer;

        _moveEvent = moveEvent;
        _moveAcceleration = moveAcceleration;
        _moveTimer.Tick += _moveEvent;
    }

    /// <summary>Stops movement and releases timer subscriptions.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        Stop(true);
        _disposed = true;
        _moveTimer.Tick -= UpdateTimer;
        _moveTimer.Tick -= _moveEvent;
    }

    /// <summary>Starts directional movement if no transition is in progress.</summary>
    public bool Engage(EditorKey moveDirection)
    {
        if (_disposed || Mode != AnimationMode.Idle)
            return false;

        if (KeyboardInput.DirectionalCameraKeys.Contains(moveDirection))
        {
            Mode = AnimationMode.Spin;
            if (!_moveTimer.IsEnabled)
                _moveTimer.IsEnabled = true;
            if (MoveKey != moveDirection)
            {
                MoveKey = moveDirection;
                MoveMultiplier = 0.0f;
            }
            return true;
        }
        else
        {
            return false;
        }
    }

    /// <summary>Starts an automatic transition with a duration measured in seconds.</summary>
    public void Animate(AnimationMode mode, float timeInSeconds)
    {
        if (_disposed)
            return;

        if (!float.IsFinite(timeInSeconds) || timeInSeconds <= 0.0f)
        {
            Stop(true);
            return;
        }

        Mode = mode;
        _autoMoveCurrent = 0.0f;
        _autoMoveStep = (float)_moveTimer.Interval.TotalSeconds / timeInSeconds;
        _autoMoveDuration = timeInSeconds;
        _autoMoveFinished = false;
        _autoMoveStart = _time.GetTimestamp();
        _moveTimer.IsEnabled = true;
    }

    /// <summary>Stops movement, optionally interrupting an automatic transition.</summary>
    public void Stop(bool force = false)
    {
        if (Mode > AnimationMode.Spin && !force)
            return;

        _moveTimer.IsEnabled = false;
        Mode = AnimationMode.Idle;
        MoveMultiplier = 0.0f;
        MoveKey = EditorKey.None;
    }

    private void UpdateTimer(object? sender, EventArgs e)
    {
        if (Mode == AnimationMode.Spin)
        {
            MoveMultiplier = Math.Clamp(MoveMultiplier + _moveAcceleration, 0.0f, 1.0f);
        }
        else if (Mode != AnimationMode.Idle)
        {
            // Progress follows the wall clock, so a slower frame rate (rendering load) does not stretch the transition.
            if (_autoMoveFinished)
            {
                _autoMoveFinished = false;
                Stop(true);
            }
            else
            {
                _autoMoveCurrent = (float)(_time.GetElapsedTime(_autoMoveStart).TotalSeconds / _autoMoveDuration);

                // The final 1.0 value is delivered for one more frame before stopping.
                if (_autoMoveCurrent >= 1.0f)
                    _autoMoveFinished = true;

                var newMultiplier = MathC.SmoothStep(0.0, 1.0, Math.Min(_autoMoveCurrent, 1.0f));
                MoveMultiplier = (float)MathC.Clamp(newMultiplier, 0.0, 1.0);
            }
        }
        else
        {
            Stop(true);
        }
    }
}
