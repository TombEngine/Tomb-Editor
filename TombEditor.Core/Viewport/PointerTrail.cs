using System;
using System.Numerics;

namespace TombEditor.Viewport;

/// <summary>
/// Remembers where the pointer was in the 3D view: the place where it is or left the view, and the place where it rested last. A user who leaves the view for another window crosses it
/// first, so the place where the pointer left is on the edge, and the place where it rested tells what the user pointed at. The pointer is hidden while the camera flies: the user aims with
/// the middle of the view then, and the trail keeps what was there when the flight ended.
/// </summary>
/// <remarks>The trail keeps the camera of each place, so a place means what it showed then, also after the camera moved.</remarks>
/// <param name="time">The clock.</param>
public sealed class PointerTrail(TimeProvider time)
{
    /// <summary>How long the pointer has to stay in one place to rest there.</summary>
    public static readonly TimeSpan RestTime = TimeSpan.FromMilliseconds(400);

    private ViewPointer? _last;
    private ViewPointer? _rest;
    private ViewPointer? _aim;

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
        _aim = null;
    }

    /// <summary>Records that the camera stopped flying, which marks the middle of the view until the next click.</summary>
    /// <param name="view">What the view showed at the end of the flight.</param>
    public void EndFlight(in ViewSnapshot view)
        => _aim = new ViewPointer(new Vector2(view.Width * 0.5f, view.Height * 0.5f), view, time.GetUtcNow(), false);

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
        _aim = null;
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

    /// <summary>Gets the middle of the view at the end of the last flight of the camera.</summary>
    /// <returns>The place, or <see langword="null"/> when there was no flight or the pointer clicked since.</returns>
    public ViewPointer? GetAim()
        => _aim;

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
