namespace TombEditor.Extensions;

/// <summary>
/// Adds a trigger, which comes last among the triggers of its sectors. New triggers come in the order of the changes, after the deleted ones are gone.
/// </summary>
/// <param name="Room">The room.</param>
/// <param name="Area">The sectors, as the room has them after the edit.</param>
/// <param name="Values">
/// What the trigger does. Without a type it is a plain trigger, without a target type it is for an object, or has the value of a condition; the timer and the extra value are 0 or nothing where the trigger can have that, and all code
/// bits are on. The target is always needed, if the trigger has one.
/// </param>
public sealed record AddTrigger(RoomId Room, SectorArea Area, LevelTrigger Values) : LevelChange
{
    /// <summary>Gets the id for the trigger, made with <see cref="ObjectId.CreateNew"/>. Without it, the editor gives one.</summary>
    public ObjectId? Id { get; init; }
}

/// <summary>
/// Changes a trigger. What is <see langword="null"/> stays as it is, and has to fit what changes.
/// </summary>
/// <remarks>
/// A trigger goes with the object or the room that it points at. One that gets another target in the same edit stays. A value that does not fit the engine, as in a level that came from another one, can stay, but cannot come.
/// </remarks>
/// <param name="Trigger">The trigger.</param>
public sealed record ChangeTrigger(ObjectId Trigger) : LevelChange
{
    /// <summary>Gets what the trigger does.</summary>
    public LevelTrigger? Values { get; init; }

    /// <summary>Gets the sectors, as the room has them after the edit. The trigger keeps its room. It comes last among the triggers of all its sectors then.</summary>
    public SectorArea? Area { get; init; }
}

/// <summary>
/// Deletes a trigger. What it points at stays.
/// </summary>
/// <param name="Trigger">The trigger.</param>
public sealed record DeleteTrigger(ObjectId Trigger) : LevelChange;
