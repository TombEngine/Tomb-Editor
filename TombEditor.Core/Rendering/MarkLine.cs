using System.Numerics;
using TombEditor.Extensions;
using TombLib.LevelData;

namespace TombEditor.Rendering;

/// <summary>
/// A line of an extension in the 3D view.
/// </summary>
/// <param name="From">One end, in units from the place of its room, unless it is at an object.</param>
/// <param name="To">The other end.</param>
/// <param name="Color">The color.</param>
public readonly record struct MarkLine(Vector3 From, Vector3 To, Vector4 Color)
{
    /// <summary>Gets the object at which the line begins, or <see langword="null"/> for <see cref="From"/>.</summary>
    public ObjectInstance? FromObject { get; init; }

    /// <summary>Gets the object at which the line ends, or <see langword="null"/> for <see cref="To"/>.</summary>
    public ObjectInstance? ToObject { get; init; }

    /// <summary>Gets whether an end of the line is at an object.</summary>
    public bool IsAtObject => FromObject is not null || ToObject is not null;

    /// <summary>Gets how the line is drawn, or <see langword="null"/> for a hairline.</summary>
    public LevelLineStyle? Style { get; init; }

    /// <summary>Finds the ends of the line as they are now.</summary>
    /// <param name="room">The room of the line.</param>
    /// <param name="from">One end in the world.</param>
    /// <param name="to">The other end in the world.</param>
    /// <returns><see langword="false"/> when an object is not in the level, or when both ends are at the same place.</returns>
    public bool TryGetEnds(Room room, out Vector3 from, out Vector3 to)
    {
        from = room.WorldPos + From;
        to = room.WorldPos + To;

        return (FromObject is null && ToObject is null) || ObjectEnds.TryFind(FromObject, ToObject, ref from, ref to);
    }
}
