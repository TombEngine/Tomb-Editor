using System;
using System.Windows.Threading;
using TombLib.WPF.Input;

namespace TombLib.Workbench.Wpf.StatusBars;

/// <summary>
/// Runs an action once, after nothing has restarted it for a moment and the user holds no mouse button.
/// </summary>
internal sealed class CalmTimer
{
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(400) };

    /// <summary>
    /// Initializes a new instance of the <see cref="CalmTimer"/> class, which waits for the first <see cref="Restart"/>.
    /// </summary>
    /// <param name="action">The action.</param>
    public CalmTimer(Action action)
        => _timer.Tick += (_, _) =>
        {
            // The timer goes on, so it asks again.
            if (IsUserDragging())
                return;

            _timer.Stop();
            action();
        };

    /// <summary>Gets or sets what tells whether the user drags something.</summary>
    public Func<bool> IsUserDragging { get; set; } = static () => HeldMouseButtons.IsAnyDown;

    /// <summary>Gets whether the action is still to come.</summary>
    public bool IsWaiting => _timer.IsEnabled;

    /// <summary>Waits the whole time from now on.</summary>
    public void Restart()
    {
        _timer.Stop();
        _timer.Start();
    }
}
