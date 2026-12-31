using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Collects what an extension adds while it starts.
/// </summary>
/// <param name="sharedLibrary">The library with the types that the extension shares with others, or <see langword="null"/> when its description file names none.</param>
internal sealed class ExtensionRegistration(Assembly? sharedLibrary) : IExtensionRegistration
{
    private readonly List<ExtensionCommand> _commands = [];
    private readonly List<ExtensionOption> _options = [];
    private readonly Dictionary<Type, object> _sharedServices = [];

    /// <summary>Gets the commands in the order in which they were added.</summary>
    public IReadOnlyList<ExtensionCommand> Commands => _commands;

    /// <summary>Gets the options in the order in which they were added.</summary>
    public IReadOnlyList<ExtensionOption> Options => _options;

    /// <summary>Gets what the extension shares with others, or <see langword="null"/> when it shares nothing.</summary>
    public ExtensionShare? Shared => sharedLibrary is null ? null : new(sharedLibrary, _sharedServices);

    /// <inheritdoc />
    public void Add(ExtensionCommand command)
    {
        CheckName("command", command.Name, _commands.Select(static other => other.Name));

        // The lists of commands refuse a command without a title, which has to end the start of the extension and not the one of the program.
        ArgumentException.ThrowIfNullOrWhiteSpace(command.Title);

        for (int i = 0; i < command.Values.Count; i++)
        {
            if (command.Values[i] is ButtonOption button)
                throw new ArgumentException($"The value \"{button.Name}\" of the command \"{command.Name}\" is a button, which has no value.");

            CheckOption("value", command.Values[i], [.. command.Values.Take(i)]);
        }

        _commands.Add(command);
    }

    /// <inheritdoc />
    public void Add(ExtensionOption option)
    {
        CheckOption("option", option, _options);
        _options.Add(option);
    }

    /// <inheritdoc />
    public void Share<T>(T service)
        where T : class
    {
        // Each extension shares types of its own library alone, so no two of them can offer the same one to a user of both.
        if (!typeof(T).IsInterface || typeof(T).Assembly != sharedLibrary)
            throw new ArgumentException($"The extension cannot share {typeof(T).Name}, which is no interface of the DLL that \"shares\" names in {ExtensionManifestReader.FileName}.");

        if (!_sharedServices.TryAdd(typeof(T), service))
            throw new ArgumentException($"The extension shares {typeof(T).Name} twice.");
    }

    private static void CheckOption(string kind, ExtensionOption option, IReadOnlyCollection<ExtensionOption> others)
    {
        CheckName(kind, option.Name, others.Select(static other => other.Name));

        if (!ExtensionOptionValues.HasValidDefault(option))
            throw new ArgumentException($"The {kind} \"{option.Name}\" cannot have its own default.");

        CheckSwitch(kind, option, "enabled", option.EnabledBy, others);
        CheckSwitch(kind, option, "disabled", option.DisabledBy, others);

        if (option.Section is { } section && string.IsNullOrWhiteSpace(section.Title))
            throw new ArgumentException($"The section of the {kind} \"{option.Name}\" has no title.");
    }

    // The switch comes first, so two switches cannot wait for each other.
    private static void CheckSwitch(string kind, ExtensionOption option, string effect, SwitchOption? wanted, IReadOnlyCollection<ExtensionOption> others)
    {
        if (wanted is null)
            return;

        if (!others.OfType<SwitchOption>().Any(other => other.Name == wanted.Name))
            throw new ArgumentException($"The {kind} \"{option.Name}\" is {effect} by the switch \"{wanted.Name}\", which has to be added before it.");

        if (option.IsOnPage && !wanted.IsOnPage)
            throw new ArgumentException($"The {kind} \"{option.Name}\" is {effect} by the switch \"{wanted.Name}\", which the user cannot see.");
    }

    private static void CheckName(string kind, string name, IEnumerable<string> others)
    {
        if (!ExtensionManifestReader.IsValidName(name))
            throw new ArgumentException($"The name \"{name}\" of the {kind} may hold only letters, digits, \"-\" and \"_\".");

        if (others.Contains(name, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException($"The extension has two {kind}s with the name \"{name}\".");
    }
}
