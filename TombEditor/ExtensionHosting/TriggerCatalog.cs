#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.NG;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells extensions what the trigger window offers, from the same lists that the edits check with (<see cref="TriggerOffers"/>).
/// </summary>
/// <param name="sessions">Gives the open level.</param>
/// <param name="ids">Numbers the objects and the rooms.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
internal sealed class TriggerCatalog(ILevelSessionHost sessions, LevelIds ids, IUiDispatcher? dispatcher = null) : ITriggerCatalog
{
    /// <inheritdoc />
    public Task<TriggerOffer?> ReadAsync(LevelTrigger values, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);

        TriggerState state = GetState(values);

        return dispatcher.RunOnUiThreadAsync(() => sessions.Current is { } session ? Read(session.Level, state) : null, cancellationToken);
    }

    private static TriggerState GetState(LevelTrigger values)
    {
        TriggerType type = values.Type is { } name ? TriggerValues.FindType(name) ?? throw new ArgumentException($"There is no trigger type {name}.", nameof(values)) : TriggerType.Trigger;

        TriggerTargetType targetType = values.TargetType is { } target
            ? TriggerValues.FindTargetType(target) ?? throw new ArgumentException($"There is no target type {target}.", nameof(values))
            : type == TriggerType.ConditionNg ? TriggerTargetType.ParameterNg : TriggerTargetType.Object;

        // The offers depend on the numbers alone.
        return new TriggerState
        {
            Type = type,
            TargetType = targetType,
            Target = GetNumber(values.Target?.Number),
            Timer = GetNumber(values.Timer?.Number),
            Plugin = GetNumber(values.Plugin ?? 0)
        };
    }

    private static TriggerParameterUshort? GetNumber(int? number)
        => number is >= short.MinValue and <= ushort.MaxValue ? new TriggerParameterUshort(unchecked((ushort)number)) : null;

    private TriggerOffer Read(Level level, TriggerState state)
    {
        var offers = new TriggerOffers(level);
        TriggerOffers.Offer extras = offers.GetExtras(state);

        return new TriggerOffer
        {
            Types = [.. NgParameterInfo.GetTriggerTypeRange(level.Settings).Select(TriggerValues.GetName).OfType<LevelTriggerType>()],
            TargetTypes = [.. NgParameterInfo.GetTargetTypeRange(level.Settings, state.Type).Select(TriggerValues.GetName).OfType<LevelTriggerTargetType>()],
            Targets = Read(offers.GetTargets(state), level),
            Timers = Read(offers.GetTimers(state), level),
            Extras = Read(extras, level),
            Plugins = Read(offers.Plugins, level),
            AreExtrasButtons = extras.IsButtons,
            CanBeOneShot = state.TargetType is not (TriggerTargetType.VolumeEvent or TriggerTargetType.GlobalEvent)
        };
    }

    private TriggerValueOffer Read(TriggerOffers.Offer offer, Level level)
    {
        var choices = new List<TriggerChoice>();
        var numbers = new List<TriggerNumbers>();

        foreach (NgParameterRange range in Flatten(offer.Range))
        {
            if (range is { Kind: NgParameterKind.LinearModel, LinearModel: { Parameters: [{ FixedStr: null, Factor: 1, Add: 0 }] } model })
                numbers.Add(new TriggerNumbers(model.Start, model.EndInclusive));
            else if (TriggerOffers.ReadList(range, level) is { } list)
                choices.AddRange(list.Select(choice => new TriggerChoice(TriggerValues.Read(choice, ids), choice.ToString() ?? string.Empty)));
            else if (range.Kind is not (NgParameterKind.VolumeEventSets or NgParameterKind.GlobalEventSets))
                numbers.Add(new TriggerNumbers(0, ushort.MaxValue));
        }

        return new TriggerValueOffer { Choices = choices, Numbers = numbers };
    }

    private static IEnumerable<NgParameterRange> Flatten(NgParameterRange range)
        => range.Kind == NgParameterKind.Choice ? range.Choices.SelectMany(Flatten) : [range];
}
