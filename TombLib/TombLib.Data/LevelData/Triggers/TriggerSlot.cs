#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.NG;

namespace TombLib.LevelData.Triggers;

/// <summary>The kinds of object that a parameter of a trigger can name.</summary>
public enum TriggerObjectKind
{
    /// <summary>A moveable.</summary>
    Moveable,

    /// <summary>A static mesh.</summary>
    Static,

    /// <summary>A camera.</summary>
    Camera,

    /// <summary>A sink.</summary>
    Sink,

    /// <summary>A flyby camera.</summary>
    FlybyCamera
}

/// <summary>The lists of event sets that a parameter of a trigger can name.</summary>
public enum TriggerEventSetKind
{
    /// <summary>The volume event sets.</summary>
    Volume,

    /// <summary>The global event sets.</summary>
    Global
}

/// <summary>A number that a parameter of a trigger can take from a fixed list, with the words that the editor shows for it.</summary>
/// <param name="Number">The number as it is stored.</param>
/// <param name="Name">The words that the editor shows for it.</param>
public sealed record TriggerChoice(int Number, string Name);

/// <summary>
/// What one parameter of a trigger (its target, timer, extra or plugin) takes for a trigger type and a target type in a level: nothing, a number (any number up to a limit, or one of a list),
/// an object of some kinds, a room, or the name of an event set. It is built from the ranges that the trigger window of the editor uses (<see cref="NgParameterInfo"/>), so a parameter that
/// the window accepts is accepted here and the other way round.
/// </summary>
public sealed class TriggerSlot
{
    private readonly NgParameterRange _range;
    private readonly NgParameterRange[] _parts;

    internal TriggerSlot(NgParameterRange range, int numberLimit, int numberMinimum = 0)
    {
        _range = range;
        _parts = range.Kind == NgParameterKind.Choice ? [.. range.Choices] : [range];
        NumberLimit = numberLimit;
        NumberMinimum = numberMinimum;

        ObjectKinds = [.. _parts.Select(static part => ObjectKindOf(part.Kind)).OfType<TriggerObjectKind>().Distinct()];
        TakesRooms = _parts.Any(static part => part.Kind == NgParameterKind.Rooms255);
        EventSets = _parts.Select(static part => EventSetKindOf(part.Kind)).OfType<TriggerEventSetKind>().Cast<TriggerEventSetKind?>().FirstOrDefault();
        TakesNumbers = _parts.Any(static part => IsNumberKind(part.Kind));
        TakesAnyNumber = _parts.Any(static part => part.Kind == NgParameterKind.AnyNumber);
    }

    /// <summary>Gets a value indicating whether the parameter is unused: it must be left empty.</summary>
    public bool IsUnused
        => _range.IsEmpty;

    /// <summary>Gets the kinds of object that the parameter can name; empty when it names no object.</summary>
    public IReadOnlyList<TriggerObjectKind> ObjectKinds { get; }

    /// <summary>Gets a value indicating whether the parameter can name a room.</summary>
    public bool TakesRooms { get; }

    /// <summary>Gets the list of event sets whose names the parameter takes, or <see langword="null"/> when it takes no name.</summary>
    public TriggerEventSetKind? EventSets { get; }

    /// <summary>Gets a value indicating whether the parameter takes a number.</summary>
    public bool TakesNumbers { get; }

    /// <summary>Gets a value indicating whether the parameter takes any number from <see cref="NumberMinimum"/> to <see cref="NumberLimit"/>, not only the numbers of a list.</summary>
    public bool TakesAnyNumber { get; }

    /// <summary>Gets the highest number that the parameter keeps when it takes any number: the level compilers keep only the low bits of a parameter (see <see cref="TriggerSlots"/>).</summary>
    public int NumberLimit { get; }

    /// <summary>Gets the lowest number that the parameter keeps when it takes any number: below 0 for a timer only.</summary>
    public int NumberMinimum { get; }

    /// <summary>Lists the numbers that the parameter can take from its lists, with their words.</summary>
    /// <param name="level">The level, whose sounds, objects and script strings some lists come from.</param>
    /// <returns>The choices in the order of their numbers, or <see langword="null"/> when a list could not be read (a list of script strings needs the language file of the script folder).</returns>
    public IReadOnlyList<TriggerChoice>? Choices(Level level)
    {
        var choices = new SortedDictionary<int, TriggerChoice>();

        foreach (NgParameterRange part in _parts.Where(static part => IsNumberKind(part.Kind) && part.Kind != NgParameterKind.AnyNumber))
        {
            IEnumerable<ITriggerParameter>? list;

            try
            {
                list = part.BuildList(level)?.ToList();
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // A list of script strings reads the language file of the script folder, which a level does not need to have.
                return null;
            }

            foreach (TriggerParameterUshort number in list?.OfType<TriggerParameterUshort>() ?? [])
                choices.TryAdd(number.Key, new TriggerChoice(number.Key, number.Name ?? number.Key.ToString()));
        }

        return [.. choices.Values];
    }

    /// <summary>Turns a number into the parameter that the editor stores for it, with the words of its list.</summary>
    /// <param name="number">The number.</param>
    /// <param name="level">The level, whose lists some choices come from.</param>
    /// <returns>The parameter, or <see langword="null"/> when the parameter does not take this number.</returns>
    public TriggerParameterUshort? ResolveNumber(int number, Level level)
    {
        if (!TakesNumbers)
            return null;

        if (Choices(level)?.FirstOrDefault(choice => choice.Number == number) is { } choice)
            return new TriggerParameterUshort((ushort)number, choice.Name);

        // A negative number is stored in all 16 bits, as the trigger window stores it.
        return TakesAnyNumber && number >= NumberMinimum && number <= NumberLimit ? new TriggerParameterUshort(unchecked((ushort)number)) : null;
    }

    /// <summary>Gets the number that a stored parameter means here, as the trigger window shows it: a parameter that takes any number can be negative.</summary>
    /// <param name="parameter">The parameter as it is stored.</param>
    /// <returns>The number, which <see cref="ResolveNumber"/> turns into the parameter again when it is in the range.</returns>
    public int NumberOf(TriggerParameterUshort parameter)
        => TakesAnyNumber ? unchecked((short)parameter.Key) : parameter.Key;

    /// <summary>Tells whether the parameter takes a value, as the trigger window checks it.</summary>
    /// <param name="parameter">The value, or <see langword="null"/> for none.</param>
    /// <returns><see langword="true"/> when the value fits.</returns>
    public bool Accepts(ITriggerParameter? parameter)
        => _range.ParameterMatches(parameter, false);

    private static bool IsNumberKind(NgParameterKind kind)
        => kind is not (NgParameterKind.Empty or NgParameterKind.Choice or NgParameterKind.Rooms255 or NgParameterKind.VolumeEventSets or NgParameterKind.GlobalEventSets) && ObjectKindOf(kind) is null;

    private static TriggerObjectKind? ObjectKindOf(NgParameterKind kind)
        => kind switch
        {
            NgParameterKind.MoveablesInLevel => TriggerObjectKind.Moveable,
            NgParameterKind.StaticsInLevel => TriggerObjectKind.Static,
            NgParameterKind.CamerasInLevel => TriggerObjectKind.Camera,
            NgParameterKind.SinksInLevel => TriggerObjectKind.Sink,
            NgParameterKind.FlybyCamerasInLevel => TriggerObjectKind.FlybyCamera,
            _ => null
        };

    private static TriggerEventSetKind? EventSetKindOf(NgParameterKind kind)
        => kind switch
        {
            NgParameterKind.VolumeEventSets => TriggerEventSetKind.Volume,
            NgParameterKind.GlobalEventSets => TriggerEventSetKind.Global,
            _ => null
        };
}
