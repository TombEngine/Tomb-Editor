#nullable enable

using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;

namespace TombEditor.Controls.Panel3D;

/// <summary>Asks for a frame of the 3D view when an animated texture in it shows its next picture, and only then.</summary>
internal sealed class TextureAnimationTimer : IDisposable
{
    private readonly Func<bool> _canAnimate;
    private readonly Action _redraw;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Input);

    // Whether the last frame has an animated texture, so that the animation goes on when the application comes back to the front.
    private bool _hasNextChange;

    /// <summary>Makes the timer, which does nothing until a frame is drawn.</summary>
    /// <param name="canAnimate">Tells whether the user can see the view.</param>
    /// <param name="redraw">Asks for a frame.</param>
    public TextureAnimationTimer(Func<bool> canAnimate, Action redraw)
    {
        _canAnimate = canAnimate;
        _redraw = redraw;
        _timer.Tick += OnTick;

        if (Application.Current is { } application)
            application.Activated += OnApplicationActivated;
    }

    /// <summary>Gets the time that the textures have been running.</summary>
    public TimeSpan Time
        => _clock.Elapsed;

    /// <summary>Gets a value that says whether a frame will be asked for.</summary>
    public bool IsWaiting
        => _timer.IsEnabled;

    /// <summary>Waits for the next picture after a frame was drawn.</summary>
    /// <param name="nextChange">The <see cref="Time"/> of the next picture, or <see langword="null"/> when no texture in the frame is animated.</param>
    public void Schedule(TimeSpan? nextChange)
    {
        _timer.Stop();
        _hasNextChange = nextChange.HasValue;

        if (nextChange is not { } change || !_canAnimate())
            return;

        TimeSpan delay = change - Time;
        _timer.Interval = delay > TimeSpan.Zero ? delay : TimeSpan.Zero;
        _timer.Start();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTick;

        if (Application.Current is { } application)
            application.Activated -= OnApplicationActivated;
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _timer.Stop();

        if (_canAnimate())
            _redraw();
    }

    private void OnApplicationActivated(object? sender, EventArgs e)
    {
        if (_hasNextChange)
            _redraw();
    }
}
