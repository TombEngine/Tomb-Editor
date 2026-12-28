#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.NG;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks the changes of an edit that are for triggers. A trigger can get what the trigger window offers.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class TriggerEditCheck(LevelSession session, LevelEditRefusals refusals)
{
    /// <summary>Checks the changes, once all other changes of the edit are known.</summary>
    /// <param name="edit">The edit.</param>
    /// <param name="targets">What the changes can name. It gets the new triggers.</param>
    /// <param name="plan">Gets the triggers.</param>
    /// <param name="drafts">The rooms with other sizes after the edit.</param>
    /// <param name="lost">What the level loses.</param>
    public void Check(LevelEdit edit, EditTargets targets, LevelEditPlan plan, RoomDrafts? drafts, LostTargets lost)
    {
        var offers = new TriggerOffers(session.Level);

        edit.ForEach<DeleteTrigger>(deleted => plan.Triggers.Deletions.Add(targets.TakeTrigger(deleted.Trigger)));

        edit.ForEach<ChangeTrigger>(changed =>
        {
            TriggerInstance trigger = targets.TakeTrigger(changed.Trigger);

            if (targets.Deleted.Contains(trigger.Room))
                throw refusals.Create("RoomDeleted");

            if (plan.Structure.CutsAway(trigger))
                throw refusals.Create("TriggerGoes");

            RectangleInt2? area = changed.Area is { } sectors ? CheckArea(sectors, trigger.Room) : null;
            TriggerState now = TriggerState.Of(trigger);
            TriggerState next = changed.Values is { } values ? Merge(values, now, targets, offers) : now;

            CheckTargets(next, lost);

            bool isSame = next.IsSameAs(now);

            if (!isSame)
                next = CheckValues(next, now, offers);

            // A room that gets another size has other numbers for its sectors.
            if (area == trigger.Area && !plan.Structure.Resizes.Exists(resize => trigger.Room.Versions.Contains(resize.Room)))
                area = null;

            if (!isSame || area is not null)
                plan.Triggers.Changes.Add(new TriggerChangePlan(trigger, next, area));
        });

        edit.ForEach<AddTrigger>((added, index) =>
        {
            Room room = targets.FindRoom(added.Room);
            var trigger = new TriggerInstance(CheckArea(added.Area, room));
            TriggerState state = CheckValues(Complete(added.Values, targets, offers), null, offers);

            CheckTargets(state, lost);
            state.Write(trigger);
            targets.Add(trigger, added.Id);
            targets.Take(trigger);
            plan.Triggers.Additions.Add((room, trigger));
            plan.Added.Add(index, trigger);
        });

        RectangleInt2 CheckArea(SectorArea sectors, Room room)
        {
            Room draft = drafts?.Get(room) ?? room;
            var area = new RectangleInt2(sectors.X, sectors.Z, sectors.X + sectors.Width - 1, sectors.Z + sectors.Length - 1);

            return sectors.Width >= 1 && sectors.Length >= 1 && draft.LocalArea.Contains(area) ? area : throw refusals.Create("SectorOutside", draft.NumXSectors, draft.NumZSectors);
        }
    }

    private void CheckTargets(TriggerState state, LostTargets lost)
    {
        if (state.PointsAt.Any(lost.Contains))
            throw refusals.Create("TargetGoes");
    }

    // A new trigger as the window begins with it, except that the target and the number of a condition or an action have to be given.
    private TriggerState Complete(LevelTrigger values, EditTargets targets, TriggerOffers offers)
    {
        var start = new TriggerState { TargetType = values.Type == LevelTriggerType.Condition ? TriggerTargetType.ParameterNg : TriggerTargetType.Object };
        TriggerState state = Merge(values, start, targets, offers);
        var zero = new TriggerParameterUshort(0);

        if (values.Timer is null && state.Type != TriggerType.ConditionNg && state.TargetType != TriggerTargetType.ActionNg && offers.GetTimers(state).TryFind(zero, out ITriggerParameter? timer))
            state = state with { Timer = timer };

        if (values.Extra is null && offers.GetExtras(state).TryFind(zero, out ITriggerParameter? extra))
            state = state with { Extra = extra };

        return state;
    }

    private TriggerState Merge(LevelTrigger values, TriggerState now, EditTargets targets, TriggerOffers offers)
    {
        if (values.CodeBits is < 0 or > TriggerValues.MaxCodeBits)
            throw refusals.Create("CodeBitsRange", TriggerValues.MaxCodeBits);

        TriggerState next = now with
        {
            Type = values.Type is { } type ? TriggerValues.FindType(type) ?? throw refusals.Create("NoTriggerType", type) : now.Type,
            TargetType = values.TargetType is { } targetType ? TriggerValues.FindTargetType(targetType) ?? throw refusals.Create("NoTargetType", targetType) : now.TargetType,
            Target = values.Target is { } target ? Find(target, targets) : now.Target,
            Timer = values.Timer is { } timer ? Find(timer, targets) : now.Timer,
            Extra = values.Extra is { } extra ? Find(extra, targets) : now.Extra,
            Plugin = values.Plugin is { } plugin ? Find(plugin, targets) : now.Plugin,
            CodeBits = values.CodeBits is { } bits && bits != (now.CodeBits & TriggerValues.MaxCodeBits) ? (byte)bits : now.CodeBits,
            IsOneShot = values.IsOneShot ?? now.IsOneShot
        };

        // The extra value of some plugins stands for the code bits, which follow it in the window.
        if (values.Extra is not null && next.Extra is TriggerParameterUshort buttons && offers.GetExtras(next).IsButtons)
        {
            next = next with
            {
                CodeBits = values.CodeBits is null ? (byte)(buttons.Key & TriggerValues.MaxCodeBits) : next.CodeBits,
                IsOneShot = values.IsOneShot ?? (buttons.Key & (TriggerValues.MaxCodeBits + 1)) != 0
            };
        }

        return next;
    }

    private ITriggerParameter? Find(TriggerValue value, EditTargets targets) => value switch
    {
        { Object: { } id } => targets.FindObject(id),
        { Room: { } id } => targets.FindRoom(id),
        { Number: { } number } => number is >= short.MinValue and <= ushort.MaxValue
            ? new TriggerParameterUshort(unchecked((ushort)number))
            : throw refusals.Create("TriggerNumber", short.MinValue, ushort.MaxValue),
        { Text: { } text } => new TriggerParameterString(text),
        _ => null
    };

    // What the trigger has already can stay, even if the level does not offer it.
    private TriggerState CheckValues(TriggerState next, TriggerState? now, TriggerOffers offers)
    {
        LevelSettings settings = session.Level.Settings;

        if (next.Type != now?.Type && !NgParameterInfo.GetTriggerTypeRange(settings).Contains(next.Type))
            throw refusals.Create("NoTriggerType", next.Type);

        if (!IsOffered(next) && (now is null || next.TargetType != now.TargetType || IsOffered(now)))
            throw refusals.Create("NoTargetType", next.TargetType);

        return next with
        {
            Plugin = next.Plugin is TriggerParameterUshort { Key: 0 } ? next.Plugin : Fit(static state => state.Plugin, _ => offers.Plugins, "NoPlugin"),
            Target = Fit(static state => state.Target, offers.GetTargets, next.Target is null ? "TargetMissing" : "TargetWrong"),
            Timer = Fit(static state => state.Timer, offers.GetTimers, "TimerWrong"),
            Extra = Fit(static state => state.Extra, offers.GetExtras, "ExtraWrong")
        };

        bool IsOffered(TriggerState state)
            => NgParameterInfo.GetTargetTypeRange(settings, state.Type).Contains(state.TargetType);

        ITriggerParameter? Fit(Func<TriggerState, ITriggerParameter?> read, Func<TriggerState, TriggerOffers.Offer> offer, string reason)
        {
            if (offer(next).TryFind(read(next), out ITriggerParameter? found))
                return found;

            if (now is not null && TriggerState.IsSame(read(next), read(now)) && !offer(now).TryFind(read(now), out _))
                return read(now);

            throw refusals.Create(reason);
        }
    }
}
