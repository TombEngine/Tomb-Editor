using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Collects what an extension adds while it starts.
/// </summary>
internal sealed class ExtensionRegistration : IExtensionRegistration
{
    private readonly List<ExtensionCommand> _commands = [];
    private readonly List<ExtensionOption> _options = [];

    /// <summary>Gets the commands in the order in which they were added.</summary>
    public IReadOnlyList<ExtensionCommand> Commands => _commands;

    /// <summary>Gets the options in the order in which they were added.</summary>
    public IReadOnlyList<ExtensionOption> Options => _options;

    /// <inheritdoc />
    public void Add(ExtensionCommand command)
    {
        CheckName("command", command.Name, _commands.Select(static other => other.Name));

        // The lists of commands refuse a command without a title, which has to end the start of the extension and not the one of the program.
        ArgumentException.ThrowIfNullOrWhiteSpace(command.Title);

        _commands.Add(command);
    }

    /// <inheritdoc />
    public void Add(ExtensionOption option)
    {
        CheckName("option", option.Name, _options.Select(static other => other.Name));

        if (!ExtensionOptionValues.HasValidDefault(option))
            throw new ArgumentException($"The option \"{option.Name}\" cannot have its own default.");

        _options.Add(option);
    }

    private static void CheckName(string kind, string name, IEnumerable<string> others)
    {
        if (!ExtensionManifestReader.IsValidName(name))
            throw new ArgumentException($"The name \"{name}\" of the {kind} may hold only letters, digits, \"-\" and \"_\".");

        if (others.Contains(name, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException($"The extension has two {kind}s with the name \"{name}\".");
    }
}
