using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions.Hosting;
using TombLib.IO;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Words the warning about a file with data of extensions that do not run, because they are not installed, turned off, or cannot start. The data is kept, but its extension does not see what the user changes.
/// </summary>
/// <param name="extensions">The extensions of the program.</param>
/// <param name="text">The language service, or <see langword="null"/> for one of its own.</param>
public sealed class MissingExtensionNotice(ExtensionHost extensions, ILocalizationService? text = null)
{
    private readonly HashSet<(string File, string Extensions)> _told = [];
    private readonly ILocalizationService _text = text ?? new LocalizationService();

    /// <summary>Gets the warning for a file that the user opens to change it. The same file gets it only once in a run of the program, because the user knows it then.</summary>
    /// <param name="file">The full path of the file.</param>
    /// <param name="parts">What the extensions keep in it.</param>
    /// <returns>The warning with the names of the extensions, or <see langword="null"/> when there is nothing to say.</returns>
    public string? Describe(string file, ExtensionParts parts)
        => Describe(file, parts.Parts.Select(static part => (part.Id, part.Name)));

    /// <summary>Gets the warning for a file of another kind that the user opens to change it, also only once.</summary>
    /// <param name="file">The full path of the file.</param>
    /// <param name="keepers">The ids and the names of the extensions that keep data in it.</param>
    /// <returns>The warning with the names of the extensions, or <see langword="null"/> when there is nothing to say.</returns>
    public string? Describe(string file, IEnumerable<(string Id, string Name)> keepers)
    {
        string names = string.Join(", ", keepers.Where(keeper => !IsRunning(keeper.Id)).Select(static keeper => keeper.Name.Length > 0 ? keeper.Name : keeper.Id));

        return names.Length > 0 && _told.Add((file.ToUpperInvariant(), names)) ? _text.Format("~TombLib.Extensions.DataWithoutExtension", names) : null;
    }

    private bool IsRunning(string id)
        => extensions.Running.Any(running => string.Equals(running.Manifest.Id, id, StringComparison.OrdinalIgnoreCase));
}
