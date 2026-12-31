using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using TombEditor.Extensions;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Numbers the rooms and the objects for the extensions. A number belongs to the instance and not to its place, so it survives a delete that is undone, and it keeps nothing alive.
/// </summary>
public sealed class LevelIds
{
    private readonly ConditionalWeakTable<object, Number> _numbers = new();
    private readonly HashSet<long> _ofExtensions = [];
    private long _last;

    /// <summary>Gets the id of a room.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The id, the same one each time.</returns>
    public RoomId GetId(Room room)
        => new(GetNumber(room));

    /// <summary>Gets the id of an object.</summary>
    /// <param name="instance">The object.</param>
    /// <returns>The id, the same one each time.</returns>
    public ObjectId GetId(ObjectInstance instance)
        => new(GetNumber(instance));

    /// <summary>Tells whether an extension made a number for something new (<see cref="RoomId.CreateNew"/>, <see cref="ObjectId.CreateNew"/>) that nothing has yet. Only the UI thread asks.</summary>
    /// <param name="number">The number.</param>
    /// <returns><see langword="true"/> when a new room or object can get it.</returns>
    public bool IsUnused(long number)
        => number < 0 && !_ofExtensions.Contains(number);

    /// <summary>Gives a new room or object the number that an extension made for it, on the UI thread.</summary>
    /// <param name="instance">The room or the object, which has no number yet.</param>
    /// <param name="number">The number (<see cref="IsUnused"/>).</param>
    public void Give(object instance, long number)
    {
        _numbers.Add(instance, new Number(number));
        _ofExtensions.Add(number);
    }

    /// <summary>Takes a number back that <see cref="Give"/> gave, when the room or the object did not come into the level, on the UI thread.</summary>
    /// <param name="instance">The room or the object.</param>
    /// <param name="number">The number.</param>
    public void TakeBack(object instance, long number)
    {
        _numbers.Remove(instance);
        _ofExtensions.Remove(number);
    }

    /// <summary>Lets a copy that takes the place of an object have its number, on the UI thread. The two are never in the level together.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="copy">The copy.</param>
    public void PassOn(ObjectInstance instance, ObjectInstance copy)
        => _numbers.AddOrUpdate(copy, new Number(GetNumber(instance)));

    private long GetNumber(object instance)
        => _numbers.GetValue(instance, _ => new Number(Interlocked.Increment(ref _last))).Value;

    private sealed record Number(long Value);
}
