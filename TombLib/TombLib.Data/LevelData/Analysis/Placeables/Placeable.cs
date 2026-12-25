#nullable enable

namespace TombLib.LevelData.Analysis.Placeables;

/// <summary>An object that the loaded wads of a level offer.</summary>
/// <param name="Kind">The kind of the object.</param>
/// <param name="Id">The slot id of the object in its kind.</param>
/// <param name="Name">The name of the slot in the catalog of the engine of the level.</param>
/// <param name="Category">What the object is for, as the catalogs tell it.</param>
/// <param name="CatalogCategory">The category that the engine catalog itself gives the slot, or <see langword="null"/> when it gives none.</param>
/// <param name="TombEngineSlot">The name of the Tomb Engine slot that the catalog maps the object to, which the category is read from; <see langword="null"/> in a Tomb Engine level and when the catalog maps none.</param>
/// <param name="Wad">The index in the wads of the level of the first loaded wad that has the object, which is the one the level uses.</param>
/// <param name="WadCount">How many loaded wads have the object.</param>
/// <param name="Frames">The number of sprites of a sprite sequence, or <see langword="null"/> for the other kinds.</param>
/// <param name="Mesh">The name of the mesh of a static mesh, or <see langword="null"/> for the other kinds and when it has none.</param>
public sealed record Placeable(
    PlaceableKind Kind,
    uint Id,
    string Name,
    PlaceableCategory Category,
    string? CatalogCategory,
    string? TombEngineSlot,
    int Wad,
    int WadCount,
    int? Frames,
    string? Mesh = null);
