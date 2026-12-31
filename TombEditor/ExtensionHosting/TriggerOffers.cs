#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.NG;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// What the trigger window offers for the values of a trigger in the open level. Each list is read once, because some come from files.
/// </summary>
/// <param name="level">The level.</param>
internal sealed class TriggerOffers(Level level)
{
    private readonly Dictionary<object, Offer> _offers = [];

    /// <summary>Gets the plugins.</summary>
    public Offer Plugins => Get("plugins", () => (NgParameterInfo.GetPluginRange(level.Settings), false));

    /// <summary>Gets the targets.</summary>
    /// <param name="state">What the trigger does.</param>
    /// <returns>The targets that go with its types, its timer and its plugin.</returns>
    public Offer GetTargets(TriggerState state)
        => Get(("target", state.Type, state.TargetType, GetNumber(state.Timer), GetNumber(state.Plugin)),
            () => (NgParameterInfo.GetTargetRange(level.Settings, state.Type, state.TargetType, state.Timer, state.Plugin), false));

    /// <summary>Gets the timers.</summary>
    /// <param name="state">What the trigger does.</param>
    /// <returns>The timers that go with its types, its target and its plugin.</returns>
    public Offer GetTimers(TriggerState state)
        => Get(("timer", state.Type, state.TargetType, GetNumber(state.Target), GetNumber(state.Plugin)),
            () => (NgParameterInfo.GetTimerRange(level.Settings, state.Type, state.TargetType, state.Target, state.Plugin), false));

    /// <summary>Gets the extra values.</summary>
    /// <param name="state">What the trigger does.</param>
    /// <returns>The extra values that go with its types, its target, its timer and its plugin.</returns>
    public Offer GetExtras(TriggerState state)
        => Get(("extra", state.Type, state.TargetType, GetNumber(state.Target), GetNumber(state.Timer), GetNumber(state.Plugin)), () =>
        {
            NgParameterRange range = NgParameterInfo.GetExtraRange(level.Settings, state.Type, state.TargetType, state.Target, state.Timer, state.Plugin, out bool isButtons);

            return (range, isButtons);
        });

    /// <summary>Reads the values of a range.</summary>
    /// <param name="range">The range.</param>
    /// <param name="level">The level.</param>
    /// <returns>The values with their names, or <see langword="null"/> when the window takes any number, also because the file with the names is missing or broken.</returns>
    public static IReadOnlyList<ITriggerParameter>? ReadList(NgParameterRange range, Level level)
    {
        if (range.IsEmpty)
            return [];

        try
        {
            return range.BuildList(level)?.ToArray();
        }
        catch (Exception)
        {
            return null;
        }
    }

    // The lists differ only by the numbers.
    private static int? GetNumber(ITriggerParameter? parameter)
        => parameter is TriggerParameterUshort number ? number.Key : null;

    private Offer Get(object key, Func<(NgParameterRange Range, bool IsButtons)> find)
    {
        if (_offers.TryGetValue(key, out Offer? known))
            return known;

        (NgParameterRange range, bool isButtons) = find();

        return _offers[key] = new Offer(range, isButtons, level);
    }

    /// <summary>What a value can be.</summary>
    internal sealed class Offer
    {
        private readonly IReadOnlyList<ITriggerParameter>? _list;

        /// <summary>Initializes a new instance of the <see cref="Offer"/> class.</summary>
        /// <param name="range">The range.</param>
        /// <param name="isButtons">Whether the value stands for the code bits.</param>
        /// <param name="level">The level.</param>
        public Offer(NgParameterRange range, bool isButtons, Level level)
        {
            Range = range;
            IsButtons = isButtons;
            _list = ReadList(range, level);
        }

        /// <summary>Gets the range.</summary>
        public NgParameterRange Range { get; }

        /// <summary>Gets a value indicating whether the value stands for the code bits and the one-shot flag, as the file of the plugin says.</summary>
        public bool IsButtons { get; }

        /// <summary>Looks for a value.</summary>
        /// <param name="value">The value.</param>
        /// <param name="found">The value as the window gives it to the trigger, a number with its name.</param>
        /// <returns><see langword="false"/> when the window does not offer it.</returns>
        public bool TryFind(ITriggerParameter? value, out ITriggerParameter? found)
        {
            found = value;

            if (!Range.ParameterMatches(value, false))
                return false;

            if (value is null or ObjectInstance or Room)
                return true;

            // The names of event sets have to be in the level, any number is a number.
            if (_list is null)
                return value is TriggerParameterUshort;

            found = _list.FirstOrDefault(item => TriggerState.IsSame(item, value));

            return found is not null;
        }
    }
}
