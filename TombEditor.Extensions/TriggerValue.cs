namespace TombEditor.Extensions;

/// <summary>
/// One of the values of a trigger: its target, its timer or its extra value. It is an object, a room, a number or a text, or nothing. An id, a number and a text become one by themselves.
/// </summary>
public sealed record TriggerValue
{
    private TriggerValue()
    { }

    /// <summary>Gets the value of a trigger that has none there.</summary>
    public static TriggerValue None { get; } = new();

    /// <summary>Gets the object, or <see langword="null"/>.</summary>
    public ObjectId? Object { get; private init; }

    /// <summary>Gets the room, or <see langword="null"/>.</summary>
    public RoomId? Room { get; private init; }

    /// <summary>Gets the number, or <see langword="null"/>. It is read as the trigger window shows it, from -32768 to 32767. A change also takes the numbers up to 65535, which are the same as the negative ones.</summary>
    public int? Number { get; private init; }

    /// <summary>Gets the text, or <see langword="null"/>: the name of an event set.</summary>
    public string? Text { get; private init; }

    /// <summary>Makes the value of an object.</summary>
    /// <param name="value">The object.</param>
    public static implicit operator TriggerValue(ObjectId value)
        => new() { Object = value };

    /// <summary>Makes the value of a room.</summary>
    /// <param name="value">The room.</param>
    public static implicit operator TriggerValue(RoomId value)
        => new() { Room = value };

    /// <summary>Makes the value of a number.</summary>
    /// <param name="value">The number.</param>
    public static implicit operator TriggerValue(int value)
        => new() { Number = value };

    /// <summary>Makes the value of a text.</summary>
    /// <param name="value">The text.</param>
    public static implicit operator TriggerValue(string value)
        => new() { Text = value };
}
