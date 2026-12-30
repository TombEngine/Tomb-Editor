using System;
using System.Collections.Generic;
using System.IO;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// What the command line of a program says about its extensions.
/// </summary>
/// <remarks>
/// <c>--extension C:\Work\Backup\bin\Debug</c> starts the extension of that folder for this run of the program, for its author, who can so debug it from where it was built. The switch can stand there several times.
/// <c>--no-extensions</c> leaves out the installed ones, for one that keeps the program from working. Both together start only those of the command line.
/// </remarks>
public sealed record ExtensionArguments
{
    /// <summary>The argument that starts the program without its installed extensions. They stay turned on.</summary>
    public const string NoExtensionsSwitch = "--no-extensions";

    /// <summary>The argument that starts an extension for this run. The folder of the extension follows it, after a space or a <c>=</c>.</summary>
    public const string ExtensionSwitch = "--extension";

    /// <summary>Gets a value indicating whether the installed extensions are left out.</summary>
    public bool NoExtensions { get; private init; }

    /// <summary>Gets the full paths of the folders of the extensions for this run.</summary>
    public IReadOnlyList<string> Folders { get; private init; } = [];

    /// <summary>Gets the other arguments, in their order.</summary>
    public IReadOnlyList<string> Rest { get; private init; } = [];

    /// <summary>
    /// Reads the command line.
    /// </summary>
    /// <param name="args">The arguments of the program.</param>
    /// <returns>What they say.</returns>
    public static ExtensionArguments Parse(IReadOnlyList<string> args)
    {
        bool noExtensions = false;
        var folders = new List<string>();
        var rest = new List<string>();

        for (int index = 0; index < args.Count; index++)
        {
            string argument = args[index];

            if (argument.Equals(NoExtensionsSwitch, StringComparison.OrdinalIgnoreCase))
                noExtensions = true;
            else if (argument.Equals(ExtensionSwitch, StringComparison.OrdinalIgnoreCase))
                folders.Add(++index < args.Count ? ToFullPath(args[index]) : string.Empty);
            else if (argument.StartsWith(ExtensionSwitch + "=", StringComparison.OrdinalIgnoreCase))
                folders.Add(ToFullPath(argument[(ExtensionSwitch.Length + 1)..]));
            else
                rest.Add(argument);
        }

        return new ExtensionArguments { NoExtensions = noExtensions, Folders = folders, Rest = rest };
    }

    // The command line of Windows makes a quotation mark of a backslash before the closing one: "C:\Work\Backup\".
    private static string ToFullPath(string folder)
    {
        string path = folder.Trim().TrimEnd('"');

        try
        {
            return path.Length == 0 ? string.Empty : Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        }
        catch (ArgumentException)
        {
            return path;
        }
    }
}
