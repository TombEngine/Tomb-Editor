#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TombLib.LevelData.Analysis;

/// <summary>
/// What a check of the level says: a text with its values, which <see cref="ToString()"/> writes in English and <see cref="ToString(Func{string, string?})"/> in the language of the user. A plain string is one too, for a
/// check that has no translations.
/// </summary>
public sealed class FindingText
{
    private static readonly FindingFormat s_more = new("More", "{0} and {1} more");

    private readonly object[] _arguments;
    private readonly string _separator;

    private FindingText(FindingFormat? format, object[] arguments, string separator = "")
    {
        Format = format;
        _arguments = arguments;
        _separator = separator;
    }

    /// <summary>Gets the format of the text, or <see langword="null"/> for a plain string or a list.</summary>
    public FindingFormat? Format { get; }

    /// <summary>Makes a text that is the same in every language.</summary>
    /// <param name="text">The text.</param>
    public static implicit operator FindingText(string text)
        => new(null, [text]);

    /// <summary>Lists things.</summary>
    /// <param name="items">The things, each a <see cref="FindingText"/> or something that is written out now.</param>
    /// <param name="maxItems">How many of them are named; the rest is counted.</param>
    /// <param name="separator">What stands between two of them.</param>
    /// <returns>The list.</returns>
    public static FindingText List(IEnumerable<object> items, int maxItems = int.MaxValue, string separator = ", ")
    {
        object[] all = [.. items];
        var named = new FindingText(null, [.. all.Take(maxItems).Select(Freeze)], separator);

        return all.Length > maxItems ? s_more.With(named, all.Length - maxItems) : named;
    }

    /// <summary>Writes the text in English.</summary>
    /// <returns>The text.</returns>
    public override string ToString()
        => ToString(static _ => null);

    /// <summary>Writes the text in the language of the user.</summary>
    /// <param name="translate">Finds the translated format of a key (<see cref="FindingFormat.Key"/>), or <see langword="null"/> to take the English one.</param>
    /// <returns>The text.</returns>
    public string ToString(Func<string, string?> translate)
    {
        object[] values = [.. _arguments.Select(argument => argument is FindingText text ? text.ToString(translate) : argument)];

        return Format is null
            ? string.Join(_separator, values)
            : string.Format(CultureInfo.InvariantCulture, translate(Format.Key) ?? Format.English, values);
    }

    internal static FindingText Of(FindingFormat format, object[] arguments)
        => new(format, [.. arguments.Select(Freeze)]);

    // A trigger, an object or a room says something else once it is changed.
    private static object Freeze(object value)
        => value is FindingText or ValueType ? value : value.ToString() ?? string.Empty;
}
