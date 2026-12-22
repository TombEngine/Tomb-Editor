#nullable enable

using System;
using System.Text.Json;

namespace TombEditor.Commands;

/// <summary>The names of enum values as the arguments and answers of the commands spell them, for the messages that name a value.</summary>
internal static class EnumNames
{
    /// <summary>Gives the name of a value in camel case, as the JSON of the commands writes it (for example <c>flipEffect</c>).</summary>
    /// <typeparam name="T">The type of the enum.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>The name.</returns>
    public static string Of<T>(T value)
        where T : struct, Enum
        => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}
