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

    private long GetNumber(object instance)
        => _numbers.GetValue(instance, _ => new Number(Interlocked.Increment(ref _last))).Value;

    private sealed record Number(long Value);
}
