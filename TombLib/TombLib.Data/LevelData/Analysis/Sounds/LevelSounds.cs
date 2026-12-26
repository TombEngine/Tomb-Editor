#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Analysis.Sounds;

/// <summary>
/// The sounds of a level as the sound list of the level settings window shows them: every sound of the loaded sound catalogs once, from the first catalog that holds its id
/// (<see cref="LevelSettings.GlobalSoundMap"/>), and every selected sound that no catalog holds, named by the engine catalog of the game version. They are ordered by id.
/// </summary>
public static class LevelSounds
{
    /// <summary>
    /// Lists the sounds of a level.
    /// </summary>
    /// <param name="settings">The settings of the level, with its sound catalogs and selected sounds.</param>
    /// <param name="nameFilter">A part of the name that a listed sound has, in any case, or <see langword="null"/> or empty for every sound.</param>
    /// <returns>The sounds, ordered by id.</returns>
    public static IReadOnlyList<LevelSound> Of(LevelSettings settings, string? nameFilter = null)
    {
        Dictionary<WadSoundInfo, int> catalogs = CatalogsOf(settings);
        HashSet<int> selected = [.. settings.SelectedSounds];
        var sounds = new List<LevelSound>();

        foreach (WadSoundInfo info in settings.GlobalSoundMap)
        {
            int? catalog = catalogs.TryGetValue(info, out int index) ? index : null;

            sounds.Add(new LevelSound(info.Id, info.Name ?? string.Empty, catalog, info, selected.Contains(info.Id)));
        }

        foreach (int id in settings.SelectedAndMissingSounds)
            sounds.Add(new LevelSound(id, TrCatalog.GetOriginalSoundName(settings.GameVersion, (uint)id), null, null, true));

        return [.. sounds.Where(sound => HasName(sound, nameFilter)).OrderBy(static sound => sound.Id)];
    }

    /// <summary>
    /// Tells whether a sound has a part of a name, in any case.
    /// </summary>
    /// <param name="sound">The sound.</param>
    /// <param name="nameFilter">The part of the name, or <see langword="null"/> or empty, which every sound has.</param>
    /// <returns><see langword="true"/> when the name of the sound holds the part.</returns>
    public static bool HasName(LevelSound sound, string? nameFilter)
        => HasName(sound.Name, nameFilter);

    /// <summary>
    /// Tells whether the name of a sound has a part, in any case.
    /// </summary>
    /// <param name="soundName">The name of the sound.</param>
    /// <param name="nameFilter">The part of the name, or <see langword="null"/> or empty, which every sound has.</param>
    /// <returns><see langword="true"/> when the name holds the part.</returns>
    public static bool HasName(string soundName, string? nameFilter)
        => string.IsNullOrEmpty(nameFilter) || soundName.Contains(nameFilter, StringComparison.InvariantCultureIgnoreCase);

    // The index of the catalog of each sound of the loaded catalogs, by the instance of the sound: the first catalog that holds it, in the order that GlobalSoundMap reads them.
    private static Dictionary<WadSoundInfo, int> CatalogsOf(LevelSettings settings)
    {
        var catalogs = new Dictionary<WadSoundInfo, int>(ReferenceEqualityComparer.Instance);

        for (int index = 0; index < settings.SoundCatalogs.Count; index++)
        {
            ReferencedSoundCatalog catalog = settings.SoundCatalogs[index];

            if (catalog.LoadException is not null || catalog.Sounds is null)
                continue;

            foreach (WadSoundInfo info in catalog.Sounds.SoundInfos)
                catalogs.TryAdd(info, index);
        }

        return catalogs;
    }
}
