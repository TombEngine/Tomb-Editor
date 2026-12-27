using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// What the command host takes for a run of a command of an extension.
/// </summary>
/// <param name="Values">The texts of the values (<see cref="ExtensionOptionValues.ToText"/>) by their names, or <see langword="null"/> when the user started the command and is asked for them.</param>
internal sealed record ExtensionCommandArguments(IReadOnlyDictionary<string, string>? Values = null)
{
    /// <summary>
    /// Reads the values for a command.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <param name="texts">The texts of the values by their names.</param>
    /// <returns>The values by their names.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The command has no such value, or it cannot have the value.</exception>
    public static IReadOnlyDictionary<string, object> Read(ExtensionCommand command, IReadOnlyDictionary<string, string> texts)
    {
        var values = new Dictionary<string, object>();

        foreach ((string name, string text) in texts)
        {
            ExtensionOption option = command.Values.FirstOrDefault(option => option.Name == name)
                ?? throw new CommandInvalidArgumentsException($"The command has no value \"{name}\".");

            values[name] = ExtensionOptionValues.TryParse(option, text, out object? value)
                ? value
                : throw new CommandInvalidArgumentsException($"The value \"{name}\" cannot be \"{text}\".");
        }

        return values;
    }
}
