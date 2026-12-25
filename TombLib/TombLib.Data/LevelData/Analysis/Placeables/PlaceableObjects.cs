#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Analysis.Placeables;

/// <summary>
/// Lists what the loaded wads of a level offer: every moveable, static mesh and sprite sequence, each once, with its name and category from the catalogs of the engine of the level.
/// </summary>
/// <remarks>
/// When several wads have an object, the level uses the one of the first wad in the order of the level settings, as the editor does; the list names that wad and counts the others. A wad that is
/// not loaded offers nothing.
/// </remarks>
public static class PlaceableObjects
{
    /// <summary>Lists what the loaded wads of a level offer.</summary>
    /// <param name="settings">The settings of the level, with its wads.</param>
    /// <returns>The objects: the moveables, then the static meshes, then the sprite sequences, each kind in the order of the slot ids.</returns>
    public static IReadOnlyList<Placeable> Of(LevelSettings settings)
    {
        var offers = new SortedDictionary<(PlaceableKind Kind, uint Id), Offer>();

        for (int index = 0; index < settings.Wads.Count; index++)
        {
            if (settings.Wads[index].Wad is not { } wad)
                continue;

            foreach (WadMoveable moveable in wad.Moveables.Values)
                Note(offers, (PlaceableKind.Moveable, moveable.Id.TypeId), moveable, index);

            foreach (WadStatic staticMesh in wad.Statics.Values)
                Note(offers, (PlaceableKind.Static, staticMesh.Id.TypeId), staticMesh, index);

            foreach (WadSpriteSequence sequence in wad.SpriteSequences.Values)
                Note(offers, (PlaceableKind.SpriteSequence, sequence.Id.TypeId), sequence, index);
        }

        TRVersion.Game version = settings.GameVersion;

        return [.. offers.Select(pair => Describe(version, pair.Key.Kind, pair.Key.Id, pair.Value))];
    }

    private static void Note(SortedDictionary<(PlaceableKind Kind, uint Id), Offer> offers, (PlaceableKind Kind, uint Id) key, IWadObject wadObject, int wad)
        => offers[key] = offers.TryGetValue(key, out Offer offer) ? offer with { Count = offer.Count + 1 } : new Offer(wadObject, wad, 1);

    private static Placeable Describe(TRVersion.Game version, PlaceableKind kind, uint id, Offer offer)
    {
        return offer.First switch
        {
            WadStatic staticMesh => new Placeable(kind, id, TrCatalog.GetStaticName(version, id), PlaceableCategories.OfStatic(version, staticMesh),
                TextOrNull(TrCatalog.GetStaticCategory(version, id)), null, offer.Wad, offer.Count, null, TextOrNull(staticMesh.Mesh.Name)),
            WadSpriteSequence sequence => new Placeable(kind, id, TrCatalog.GetSpriteSequenceName(version, id), PlaceableCategory.Other,
                null, PlaceableCategories.TombEngineSpriteSlotOf(version, id), offer.Wad, offer.Count, sequence.Sprites.Count),
            _ => new Placeable(kind, id, TrCatalog.GetMoveableName(version, id), PlaceableCategories.OfMoveable(version, id),
                TextOrNull(TrCatalog.GetMoveableCategory(version, id)), PlaceableCategories.TombEngineSlotOf(version, id), offer.Wad, offer.Count, null)
        };
    }

    private static string? TextOrNull(string? text)
        => string.IsNullOrEmpty(text) ? null : text;

    // The object of the first wad that has the slot (the one the level uses), the index of that wad, and how many wads have the slot.
    private readonly record struct Offer(IWadObject First, int Wad, int Count);
}
