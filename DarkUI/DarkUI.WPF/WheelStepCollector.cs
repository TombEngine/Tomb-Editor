using System;
using System.Windows.Input;

namespace DarkUI.WPF;

/// <summary>
/// Turns the wheel into whole steps, for a control that changes by one per notch. A mouse sends a whole notch at once; a touchpad sends many small parts of one, which are collected here until they
/// are a notch. Each control needs an instance of its own.
/// </summary>
public sealed class WheelStepCollector
{
    private int _rest;

    /// <summary>Adds a turn of the wheel to the rest of the ones before. A turn in the other direction drops that rest.</summary>
    /// <param name="delta">The <see cref="MouseWheelEventArgs.Delta"/> of the event.</param>
    /// <returns>1 for a step up, -1 for a step down, or 0 while the step is not whole. An event is one step at most, however fast the wheel is.</returns>
    public int Collect(int delta)
    {
        if (Math.Sign(delta) != Math.Sign(_rest))
            _rest = 0;

        int turn = _rest + delta;

        _rest = turn % Mouse.MouseWheelDeltaForOneLine;

        return Math.Abs(turn) < Mouse.MouseWheelDeltaForOneLine ? 0 : Math.Sign(turn);
    }
}
