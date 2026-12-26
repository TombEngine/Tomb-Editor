#nullable enable

namespace TombEditor.Commands.Triggers;

/// <summary>
/// The cores of the Triggers command group: what the commands <c>triggers.*</c> run for an agent. Each one takes its rooms and objects by address, shows nothing and leaves the selection of the
/// user alone; an edit is one undo step of the editor.
/// </summary>
/// <remarks>
/// A trigger is checked as the trigger window of the editor checks it, and more strictly: a type or a target type that the level does not have, and a parameter that does not fit, are refused
/// instead of asked about. A slot, an address or a value that names nothing throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>; a stale address and a type that the
/// game version of the level does not have throw <see cref="CommandRefusedException"/>. Nothing changes before a refusal.
/// </remarks>
public interface ITriggerServices
{
    /// <summary>Tells which trigger types and target types the level has and what the parameters of a trigger take.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The options.</returns>
    TriggerOptionsResult Options(TriggerOptionsArguments arguments);

    /// <summary>Adds a trigger to an area of a room.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The new trigger.</returns>
    TriggerResult Add(AddTriggerArguments arguments);

    /// <summary>Changes a trigger.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The trigger after the change.</returns>
    TriggerResult Edit(EditTriggerArguments arguments);
}
