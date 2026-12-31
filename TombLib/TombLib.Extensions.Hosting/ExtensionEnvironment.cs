using System;
using System.Collections.Generic;
using System.Reflection;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// What a program tells the host of its extensions about itself.
/// </summary>
/// <param name="ProgramId">The name of the program in the description files of the extensions, such as <c>TombEditor</c>.</param>
/// <param name="ProgramName">The name of the program that the user sees, such as <c>Tomb Editor</c>.</param>
/// <param name="Folder">The full path of the folder that has one folder for each extension.</param>
/// <param name="DataFolder">The full path of the folder that has one folder for the files of each extension.</param>
/// <param name="GetLanguage">Gets the tag of the language of the program, such as <c>en</c>, or <see langword="null"/> before a language is loaded.</param>
public sealed record ExtensionEnvironment(string ProgramId, string ProgramName, string Folder, string DataFolder, Func<string?> GetLanguage)
{
    /// <summary>
    /// Gets the full path of the folder with the extensions that come with the program, which has one folder for each, or <see langword="null"/> when none come with it. It need not exist. Nothing is
    /// written there: an update of the program brings their new versions. When <see cref="Folder"/> has an extension with the same id, that one counts.
    /// </summary>
    public string? SuppliedFolder { get; init; }

    /// <summary>Gets the library with what extensions can use in this program alone, or <see langword="null"/> when the program has none.</summary>
    public Assembly? ProgramLibrary { get; init; }

    /// <summary>Gets the other libraries that extensions can use in this program, such as the one of the panels.</summary>
    public IReadOnlyList<Assembly> MoreLibraries { get; init; } = [];

    /// <summary>Gets the full path of the log file of the program, or <see langword="null"/> when it has none.</summary>
    public string? LogFile { get; init; }

    /// <summary>Gets what tells whether extensions see the command of the program with an id and can run it, or <see langword="null"/> when they can all. The commands of the extensions are not asked for.</summary>
    /// <remarks>A program sets it when its command host has commands that are not for the user, such as parts of a longer task.</remarks>
    public Func<string, bool>? OffersCommand { get; init; }

    /// <summary>Gets the libraries through which the program and its extensions pass objects to each other.</summary>
    internal IEnumerable<AssemblyName> Libraries
    {
        get
        {
            yield return typeof(IExtension).Assembly.GetName();

            if (ProgramLibrary is not null)
                yield return ProgramLibrary.GetName();

            foreach (Assembly library in MoreLibraries)
                yield return library.GetName();
        }
    }
}
