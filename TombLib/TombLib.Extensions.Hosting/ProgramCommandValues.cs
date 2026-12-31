using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// The values that a command of a program takes from an extension, which a program registers for each command that can be run without asking the user. The command host gets them as the
/// arguments of the command, a member for each value.
/// </summary>
/// <param name="CommandId">The id of the command.</param>
/// <param name="GetOptions">
/// Gets the values as options are described, with the names of the arguments of the command. It is asked at each use, on any thread, because a default can be what the user has set at the moment.
/// </param>
public sealed record ProgramCommandValues(string CommandId, Func<IReadOnlyList<ExtensionOption>> GetOptions)
{
    /// <summary>
    /// Gets the names of the values that the command goes without: when an extension leaves out such a value, the command does not get the default of the option, but works out its own.
    /// </summary>
    public IReadOnlyList<string> Optional { get; init; } = [];

    /// <summary>
    /// Makes the arguments of the command.
    /// </summary>
    /// <param name="values">The values by their names. One that is missing has its default.</param>
    /// <param name="refusal">Why the values cannot be used, or <see langword="null"/>.</param>
    /// <returns>The arguments.</returns>
    internal JsonElement CreateArguments(IReadOnlyDictionary<string, object> values, out string? refusal)
    {
        IReadOnlyList<ExtensionOption> options = GetOptions();
        var arguments = new JsonObject();

        refusal = values.Keys.FirstOrDefault(name => options.All(option => option.Name != name)) is { } unknown ? ExtensionCommandArguments.DescribeUnknown(unknown) : null;

        foreach (ExtensionOption option in options)
        {
            if (!values.ContainsKey(option.Name) && Optional.Contains(option.Name))
                continue;

            string text = ExtensionOptionValues.ToText(values.GetValueOrDefault(option.Name) ?? ExtensionOptionValues.GetDefault(option));

            if (!ExtensionOptionValues.TryParse(option, text, out object? value) || !CanBe(option, value))
                refusal ??= ExtensionCommandArguments.DescribeWrong(option.Name, text);
            else
                arguments[option.Name] = ToJson(option, value);
        }

        return JsonSerializer.SerializeToElement(arguments);
    }

    // A window would keep the user from such a value: a file is named with its whole path, because the folder of the program can be any one, and a number without digits after the point is whole.
    private static bool CanBe(ExtensionOption option, object value) => option switch
    {
        FileOption => value is string path && Path.IsPathFullyQualified(path),
        NumberOption { Decimals: 0 } => value is double number && double.IsInteger(number),
        _ => true
    };

    private static JsonNode? ToJson(ExtensionOption option, object value) => value switch
    {
        double number when option is NumberOption { Decimals: 0 } => JsonValue.Create(Convert.ToInt32(number, CultureInfo.InvariantCulture)),
        double number => JsonValue.Create(number),
        bool isOn => JsonValue.Create(isOn),
        _ => JsonValue.Create(ExtensionOptionValues.ToText(value))
    };
}
