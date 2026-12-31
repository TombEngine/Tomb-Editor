#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Knows what the level loses by an edit, so that no trigger can point at it afterwards.
/// </summary>
/// <param name="targets">Knows the deleted rooms.</param>
/// <param name="plan">The plan, which has the changes of all objects already.</param>
internal sealed class LostTargets(EditTargets targets, LevelEditPlan plan)
{
    private readonly HashSet<ObjectInstance> _deleted = [.. plan.Deletions];
    private readonly Dictionary<ObjectInstance, Room> _moved = plan.Changes.Where(static change => change.Room is not null).ToDictionary(static change => (ObjectInstance)change.Instance, static change => change.Room!);

    /// <summary>Tells whether an object goes by a change of its own.</summary>
    /// <param name="parameter">What a trigger points at.</param>
    /// <returns><see langword="true"/> when a change deletes it.</returns>
    public bool IsDeleted(ITriggerParameter parameter)
        => parameter is ObjectInstance instance && _deleted.Contains(instance);

    /// <summary>Gets the deleted room that something goes with.</summary>
    /// <param name="parameter">What a trigger points at.</param>
    /// <returns>The room, or <see langword="null"/> when it does not go with a room.</returns>
    public Room? FindDeletedRoom(ITriggerParameter parameter)
    {
        Room? room = parameter switch
        {
            Room itself => itself,
            ObjectInstance instance when Level.IsTriggerTarget(instance) => _moved.GetValueOrDefault(instance) ?? instance.Room,
            _ => null
        };

        return room is not null && targets.Deleted.Contains(room) ? room : null;
    }

    /// <summary>Tells whether the level loses something.</summary>
    /// <param name="parameter">What a trigger points at.</param>
    /// <returns><see langword="true"/> when it goes, by itself or with its room.</returns>
    public bool Contains(ITriggerParameter parameter)
        => IsDeleted(parameter) || FindDeletedRoom(parameter) is not null;
}
