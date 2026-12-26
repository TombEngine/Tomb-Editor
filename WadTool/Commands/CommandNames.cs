#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace WadTool.Commands;

/// <summary>
/// Reads the string arguments of the commands that name one value of a closed set, such as a game version or the type of an animation command: the argument must be exactly one of
/// the names that the description lists, in any case and without the spaces around it. A number, a list of names or a name of a value that the set leaves out is refused, which
/// <see cref="Enum.TryParse{TEnum}(string, bool, out TEnum)"/> would take.
/// </summary>
internal static class CommandNames
{
    /// <summary>Finds the value that a name stands for.</summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="text">The name that the caller gave.</param>
    /// <param name="values">The values that may be named, in the order that the refusal lists them.</param>
    /// <param name="nameOf">The name of a value, as the arguments spell it.</param>
    /// <param name="what">What the name names, for the refusal, such as <c>game version</c>.</param>
    /// <param name="where">The place of the argument that starts the refusal, such as <c>Command 2: </c>, or empty.</param>
    /// <returns>The value whose name is <paramref name="text"/>.</returns>
    /// <exception cref="ArgumentException">No value has the name.</exception>
    public static T Parse<T>(string text, IReadOnlyList<T> values, Func<T, string> nameOf, string what, string where = "")
    {
        string wanted = text.Trim();

        foreach (var value in values)
        {
            if (string.Equals(nameOf(value), wanted, StringComparison.OrdinalIgnoreCase))
                return value;
        }

        throw new ArgumentException(
            (where.Length == 0 ? "The " : where + "the ") + what + " is one of " + string.Join(", ", values.Select(nameOf)) + ", not \"" + text + "\".");
    }

    /// <summary>Finds the enum value that a name stands for, among every value of the enum, named in camel case.</summary>
    /// <typeparam name="T">The type of the enum.</typeparam>
    /// <param name="text">The name that the caller gave.</param>
    /// <param name="what">What the name names, for the refusal.</param>
    /// <param name="where">The place of the argument that starts the refusal, or empty.</param>
    /// <returns>The value whose name is <paramref name="text"/>.</returns>
    /// <exception cref="ArgumentException">No value has the name.</exception>
    public static T Parse<T>(string text, string what, string where = "")
        where T : struct, Enum
        => Parse(text, Enum.GetValues<T>(), CamelName, what, where);

    /// <summary>Gives the name of an enum value in camel case, as the JSON of the commands writes it (for example <c>flipEffect</c>).</summary>
    /// <typeparam name="T">The type of the enum.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>The name.</returns>
    public static string CamelName<T>(T value)
        where T : struct, Enum
        => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}
