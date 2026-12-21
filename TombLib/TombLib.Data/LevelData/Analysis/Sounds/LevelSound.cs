#nullable enable

using TombLib.Wad;

namespace TombLib.LevelData.Analysis.Sounds;

/// <summary>A sound of a level: a sound of its sound catalogs, or a selected sound that no catalog holds.</summary>
/// <param name="Id">The id of the sound.</param>
/// <param name="Name">The name of the sound in its catalog; for a selected sound that no catalog holds, its name in the engine catalog of the game version.</param>
/// <param name="Catalog">
/// The index in <see cref="LevelSettings.SoundCatalogs"/> of the catalog that the level takes the sound from (the first loaded catalog that holds its id), or <see langword="null"/> when no
/// catalog holds it.
/// </param>
/// <param name="Info">The sound as its catalog describes it, or <see langword="null"/> when no catalog holds it.</param>
/// <param name="Selected">Whether the sound is selected, so the compiler includes it.</param>
public sealed record LevelSound(int Id, string Name, int? Catalog, WadSoundInfo? Info, bool Selected);
