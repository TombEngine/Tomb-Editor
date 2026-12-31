#nullable enable

using System;
using TombLib.Utils;

namespace TombEditor.LevelFiles;

/// <summary>
/// The words for a file of a level that a loader or the compiler could not read, for the callers that cannot ask the user for another file.
/// </summary>
internal static class UnloadableResource
{
    /// <summary>Describes the file and the reason.</summary>
    /// <param name="description">What the loader would ask the user.</param>
    /// <returns>The message.</returns>
    public static string Describe(IDialogDescription description) => description switch
    {
        DialogDescriptonTextureUnloadable texture => Describe("texture", texture.Texture.Path, texture.Texture.LoadException),
        DialogDescriptonWadUnloadable wad => Describe("wad", wad.Wad.Path, wad.Wad.LoadException),
        DialogDescriptonSoundsCatalogUnloadable sounds => Describe("sound catalog", sounds.Sounds.Path, sounds.Sounds.LoadException),
        _ => "A resource of the level could not be loaded."
    };

    /// <summary>Tells whether the file was loaded after all, such as another one that the user chose.</summary>
    /// <param name="description">What the loader asked the user.</param>
    /// <returns><see langword="true"/> when it was.</returns>
    public static bool IsLoaded(IDialogDescription description) => description switch
    {
        DialogDescriptonTextureUnloadable texture => texture.Texture.LoadException is null,
        DialogDescriptonWadUnloadable wad => wad.Wad.LoadException is null,
        DialogDescriptonSoundsCatalogUnloadable sounds => sounds.Sounds.LoadException is null,
        _ => false
    };

    private static string Describe(string what, string path, Exception? reason)
        => $"The {what} '{path}' could not be loaded: {reason?.Message}";
}
