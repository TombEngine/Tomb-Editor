#nullable enable

namespace TombEditor.Commands.Triggers;

/// <summary>
/// The ids of the cores of the Triggers command group. The triggers are read back with <c>triggers.list</c> and <c>objects.get</c>, deleted with <c>objects.delete</c> and split with
/// <c>objects.split-sector-object</c>.
/// </summary>
public static class TriggersCommandIds
{
    /// <summary>The Query that tells which trigger types and target types the level has and what the parameters of a trigger take (<see cref="TriggerOptionsArguments"/>, answering <see cref="TriggerOptionsResult"/>).</summary>
    public const string Options = "triggers.options";

    /// <summary>Adds a trigger to an area of a room (<see cref="AddTriggerArguments"/>, answering <see cref="TriggerResult"/>).</summary>
    public const string Add = "triggers.add";

    /// <summary>Changes the type, the target, the parameters, the switches or the sectors of a trigger (<see cref="EditTriggerArguments"/>, answering <see cref="TriggerResult"/>).</summary>
    public const string Edit = "triggers.edit";
}
