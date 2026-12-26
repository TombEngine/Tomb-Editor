using System;
using System.Numerics;

namespace TombEditor.Viewport;

/// <summary>
/// Remembers where the pointer was in the 3D view: the place where it is or left the view, and the place where it rested last. A user who leaves the view for another window crosses it
/// first, so the place where the pointer left is on the edge, and the place where it rested tells what the user pointed at. The pointer is hidden while the camera flies: the user aims with
/// the middle of the view then, and goes on aiming with the camera after the flight until the pointer clicks or something is selected.
/// </summary>
/// <remarks>The trail keeps the camera of each place, so a place means what it showed then, also after the camera moved.</remarks>
/// <param name="time">The clock.</param>
public sealed class PointerTrail(TimeProvider time)
{
    /// <summary>How long the pointer has to stay in one place to rest there.</summary>
    public static readonly TimeSpan RestTime = TimeSpan.FromMilliseconds(400);

    private ViewPointer? _last;
    private ViewPointer? _rest;

    /// <summary>Gets a value indicating whether the user flew with the camera, and has not clicked or selected anything since, so that the middle of the view is what they point at.</summary>
    public bool IsAiming { get; private set; }

    /// <summary>Records a move of the pointer.</summary>
    /// <param name="pixel">The place, in pixels from the top left corner of the view.</param>
    /// <param name="view">What the view shows.</param>
    public void Move(Vector2 pixel, in ViewSnapshot view)
    {
        // Windows repeats the last place when the window under the pointer changes.
        if (_last is { Inside: true } same && same.Pixel == pixel)
            return;

        KeepRest(view);
        _last = new ViewPointer(pixel, view, time.GetUtcNow(), true);
    }

    /// <summary>Records a click, which marks a place as a rest does.</summary>
    /// <param name="pixel">The place, in pixels from the top left corner of the view.</param>
    /// <param name="view">What the view shows.</param>
    public void Press(Vector2 pixel, in ViewSnapshot view)
    {
        Move(pixel, view);
        _rest = new ViewPointer(pixel, view, time.GetUtcNow(), false);
        IsAiming = false;
    }

    /// <summary>Records that the camera stopped flying.</summary>
    public void EndFlight()
        => IsAiming = true;

    /// <summary>Records that something else than the camera names a place now, such as a selection.</summary>
    public void StopAiming()
        => IsAiming = false;

    /// <summary>Records that the pointer left the view.</summary>
    /// <param name="view">What the view shows.</param>
    public void Leave(in ViewSnapshot view)
    {
        if (_last is not { Inside: true } last)
            return;

        KeepRest(view);
        _last = last with { View = view, Time = time.GetUtcNow(), Inside = false };
    }

    /// <summary>Forgets every place, for example when another level is opened.</summary>
    public void Clear()
    {
        _last = null;
        _rest = null;
        IsAiming = false;
    }

    /// <summary>Gets the place where the pointer is, or where it was when it left the view.</summary>
    /// <param name="view">What the view shows now, which a pointer that is still in the view points into.</param>
    /// <returns>The place, or <see langword="null"/> when the pointer was not in the view yet.</returns>
    public ViewPointer? GetLast(in ViewSnapshot view)
        => _last is { Inside: true } last ? last with { View = view } : _last;

    /// <summary>Gets the last place where the pointer rested or clicked.</summary>
    /// <param name="view">What the view shows now.</param>
    /// <returns>The place, or <see langword="null"/> when it rested nowhere yet.</returns>
    public ViewPointer? GetRest(in ViewSnapshot view)
        => IsResting(out ViewPointer last) ? last with { View = view } : _rest;

    private void KeepRest(in ViewSnapshot view)
    {
        if (IsResting(out ViewPointer last))
            _rest = last with { View = view, Inside = false };
    }

    private bool IsResting(out ViewPointer last)
    {
        last = _last ?? default;

        return last.Inside && time.GetUtcNow() - last.Time >= RestTime;
    }
}
