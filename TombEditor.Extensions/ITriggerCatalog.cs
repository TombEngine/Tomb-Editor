using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// Tells what the triggers of the open level can hold, as the trigger window offers it: the types of the engine, the flip effects, actions and conditions of TRNG and of its plugins with their texts, and what each of
/// them takes. It can be used on any thread. Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <example>
/// What the flip effect 45 of TRNG does, and what its timer means:
/// <code>
/// var effect = new LevelTrigger { TargetType = LevelTriggerTargetType.FlipEffect, Target = 45 };
/// TriggerOffer? offer = await catalog.ReadAsync(effect, cancellationToken);
/// string? text = offer?.Targets.Choices.FirstOrDefault(choice => choice.Value == effect.Target)?.Text;
/// IReadOnlyList&lt;TriggerChoice> timers = offer?.Timers.Choices ?? [];
/// </code>
/// </example>
public interface ITriggerCatalog
{
    /// <summary>
    /// Reads what each value of a trigger can be, when the others are as given. As in the window, one value follows from another: the target types from the type, the targets from both, what the timer takes from the flip effect,
    /// and what the target of an action takes from its number, which is the timer.
    /// </summary>
    /// <param name="values">What is known of the trigger. It is a plain trigger without a type, and for an object without a target type.</param>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>The offer, or <see langword="null"/> when no level is open.</returns>
    /// <exception cref="ArgumentException">The type or the target type is none of the list.</exception>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<TriggerOffer?> ReadAsync(LevelTrigger values, CancellationToken cancellationToken = default);
}

/// <summary>
/// What the values of a trigger can be.
/// </summary>
public sealed record TriggerOffer
{
    /// <summary>Gets the types that triggers of the level can have.</summary>
    public required IReadOnlyList<LevelTriggerType> Types { get; init; }

    /// <summary>Gets the target types that go with the type.</summary>
    public required IReadOnlyList<LevelTriggerTargetType> TargetTypes { get; init; }

    /// <summary>Gets the targets.</summary>
    public required TriggerValueOffer Targets { get; init; }

    /// <summary>Gets the timers. For a condition and an action it is their number.</summary>
    public required TriggerValueOffer Timers { get; init; }

    /// <summary>Gets the extra values.</summary>
    public required TriggerValueOffer Extras { get; init; }

    /// <summary>Gets the TRNG plugins (<see cref="LevelTrigger.Plugin"/>).</summary>
    public required TriggerValueOffer Plugins { get; init; }

    /// <summary>
    /// Gets whether the extra value stands for the buttons of the trigger: the code bits, and 32 for the one-shot flag. The two follow it then, so an edit needs the extra value alone. Some plugins of TRNG have it so, and
    /// <see cref="Extras"/> says what each number does.
    /// </summary>
    public bool AreExtrasButtons { get; init; }

    /// <summary>Gets whether the trigger can work only once (<see cref="LevelTrigger.IsOneShot"/>). An event set has events of its own for that.</summary>
    public bool CanBeOneShot { get; init; }
}

/// <summary>
/// What one value of a trigger can be: one of the choices, or a number of one of the ranges. When there are none of both, the trigger has no such value (<see cref="TriggerValue.None"/>).
/// </summary>
public sealed record TriggerValueOffer
{
    /// <summary>Gets the choices with their texts.</summary>
    public IReadOnlyList<TriggerChoice> Choices { get; init; } = [];

    /// <summary>Gets the ranges of plain numbers, which have no text.</summary>
    public IReadOnlyList<TriggerNumbers> Numbers { get; init; } = [];
}

/// <summary>
/// One of the values that a trigger can have.
/// </summary>
/// <param name="Value">The value.</param>
/// <param name="Text">The text of the trigger window, such as the name of an object or what a flip effect does.</param>
public sealed record TriggerChoice(TriggerValue Value, string Text);

/// <summary>
/// A range of numbers.
/// </summary>
/// <param name="First">The first one.</param>
/// <param name="Last">The last one. Those above 32767 are the negative ones (<see cref="TriggerValue.Number"/>).</param>
public readonly record struct TriggerNumbers(int First, int Last);
