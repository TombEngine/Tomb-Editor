using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Collects what an extension adds while it starts.
/// </summary>
internal sealed class ExtensionRegistration : IExtensionRegistration
{
    private readonly List<ExtensionCommand> _commands = [];

    /// <summary>Gets the commands in the order in which they were added.</summary>
    public IReadOnlyList<ExtensionCommand> Commands => _commands;

    /// <inheritdoc />
    public void Add(ExtensionCommand command)
    {
        if (!ExtensionManifestReader.IsValidName(command.Name))
            throw new ArgumentException($"The name \"{command.Name}\" of a command may hold only letters, digits, \"-\" and \"_\".", nameof(command));

        // The lists of commands refuse a command without a title, which has to end the start of the extension and not the one of the editor.
        ArgumentException.ThrowIfNullOrWhiteSpace(command.Title);

        if (_commands.Any(other => string.Equals(other.Name, command.Name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"The extension adds two commands with the name \"{command.Name}\".", nameof(command));

        _commands.Add(command);
    }
}
