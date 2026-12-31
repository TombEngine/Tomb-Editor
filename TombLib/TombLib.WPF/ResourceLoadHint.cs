using System;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.WPF.Services.Abstract;

namespace TombLib.WPF;

/// <summary>
/// The text of a panel that shows a level resource (a texture, a wad, an imported geometry) while it has none to show: what a click on the panel
/// loads, or, for a resource that failed to load, why and where it was looked for. The panel shows the text in an empty state.
/// </summary>
public static class ResourceLoadHint
{
    // Absolute keys, so a localization service that is scoped to a view model reads them too.
    private const string KeyPrefix = "~TombLib.LoadHint.";

    /// <summary>
    /// Returns the text of a panel with no resource to show: a resource that failed to load, or the hint to load one.
    /// </summary>
    /// <param name="localization">The service that reads the texts.</param>
    /// <param name="type">The kind of resource that a click on the panel loads.</param>
    /// <param name="failed">The resource that failed to load, or <see langword="null"/> when there is none and the panel asks for a new one.</param>
    /// <param name="settings">The settings of the level, which resolve the path of the resource.</param>
    /// <returns>
    /// The hint to load a resource of the kind when <paramref name="failed"/> has no path; otherwise, why it failed, that a click chooses a
    /// replacement, and the absolute path.
    /// </returns>
    public static string For(ILocalizationService localization, ReloadableResourceType type, IReloadableResource? failed, LevelSettings settings)
    {
        string? path = failed?.GetPath();

        if (failed is null || string.IsNullOrEmpty(path))
            return localization[KeyPrefix + type];

        string absolutePath = settings.MakeAbsolute(path) ?? path;
        string fileName = PathC.GetFileNameWithoutExtensionTry(absolutePath) ?? string.Empty;
        string reason = PathC.IsFileNotFoundException(failed.LoadException) ? "FileNotFound" : "LoadFailed";

        return localization.Format(KeyPrefix + reason, fileName)
            + Environment.NewLine + localization[KeyPrefix + "ChooseReplacement"]
            + Environment.NewLine + absolutePath;
    }
}
