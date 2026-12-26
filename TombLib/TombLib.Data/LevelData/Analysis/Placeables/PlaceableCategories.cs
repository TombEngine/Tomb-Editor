#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TombLib.LevelData.Engines;
using TombLib.LuaProperties;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Analysis.Placeables;

/// <summary>
/// Tells what an object of the wads is for (<see cref="PlaceableCategory"/>), from the data of the catalogs that the editor loads: the engine catalogs (<see cref="TrCatalog"/>) and the property
/// catalog of Tomb Engine (<see cref="LuaPropertyCatalog"/>).
/// </summary>
/// <remarks>
/// <para>
/// The engine catalogs map every moveable of a classic engine to its Tomb Engine slot (the <c>ten</c> attribute), so the categories of every engine are read in the one vocabulary of the Tomb Engine
/// slots. A moveable is, in this order:
/// </para>
/// <list type="number">
/// <item><description>the category that the catalog of its engine gives the slot (the <c>category</c> attribute, which the content browser shows), when that names one of the categories,
/// for example <c>Enemy</c> or <c>Key item</c>;</description></item>
/// <item><description>an AI object when the catalog of its engine flags it as AI, internal when that catalog hides it, and Lara in slot 0;</description></item>
/// <item><description>an enemy, a trap or a vehicle when the property catalog of Tomb Engine gives its Tomb Engine slot properties of the category "Enemy Parameters", "Trap parameters" or
/// a "Vehicle" category;</description></item>
/// <item><description>otherwise what the name of its Tomb Engine slot (or of its own slot, when the catalog maps it to none) says by the naming families that every engine shares: KEY_ITEM,
/// PUZZLE_ITEM, KEY_HOLE, PUZZLE_HOLE and PUZZLE_DONE, the SWITCH slots, the DOOR and TRAPDOOR slots, the trap slots (spikes, blades, darts, rolling balls and boulders, saws,
/// pendulums, the sword of Damocles and hammers), and the other ITEM slots, which are pickups;</description></item>
/// <item><description>and Other when nothing above applies.</description></item>
/// </list>
/// <para>
/// So the categories reach as far as the catalogs do: an enemy that neither catalog describes, or a trap that neither catalog describes and whose slot name is in no trap family, is Other. A static mesh takes the category that the engine catalog names in the same way;
/// otherwise it is Shatterable when it shatters in the game (<see cref="IsShatterable"/>), as the content browser shows it, and Other otherwise.
/// </para>
/// </remarks>
public static class PlaceableCategories
{
    private const string EnemyProperties = "Enemy Parameters";
    private const string TrapProperties = "Trap parameters";
    private const string VehiclePropertiesPrefix = "Vehicle";

    private static readonly Regex s_nameSeparators = new("[^A-Za-z0-9]+", RegexOptions.Compiled);
    private static readonly char[] s_digits = ['0', '1', '2', '3', '4', '5', '6', '7', '8', '9'];

    private static readonly HashSet<string> s_trapParts = new(StringComparer.Ordinal)
    {
        "SPIKE", "SPIKES", "SPIKY", "SPIKEY", "SPIKED", "SPIKEBALL",
        "BLADE", "BLADES", "4BLADE", "4BLADES",
        "DART", "DARTS",
        "ROLLINGBALL", "BOULDER", "BOULDERS",
        "SAW", "PENDULUM", "DAMOCLES"
    };

    /// <summary>Tells what a moveable is for.</summary>
    /// <param name="version">The engine of the level.</param>
    /// <param name="id">The slot id of the moveable.</param>
    /// <returns>The category; <see cref="PlaceableCategory.Other"/> when the catalogs say nothing about the slot.</returns>
    public static PlaceableCategory OfMoveable(TRVersion.Game version, uint id)
    {
        TRVersion.Game native = version.Native();

        if (Named(TrCatalog.GetMoveableCategory(native, id)) is { } named)
            return named;

        if (TrCatalog.IsMoveableAI(native, id))
            return PlaceableCategory.AiObject;

        if (TrCatalog.IsHidden(native, id))
            return PlaceableCategory.Internal;

        if (id == WadMoveableId.Lara.TypeId)
            return PlaceableCategory.Lara;

        uint? slot = TombEngineSlotId(native, id);

        if (slot is null)
            return OfName(TrCatalog.GetMoveableName(native, id));

        return OfProperties(slot.Value) ?? OfName(TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, slot.Value));
    }

    /// <summary>Tells what a static mesh is for.</summary>
    /// <param name="version">The engine of the level.</param>
    /// <param name="staticMesh">The static mesh, as the wad that the level uses has it.</param>
    /// <returns>The category that the engine catalog names, or else <see cref="PlaceableCategory.Shatterable"/> or <see cref="PlaceableCategory.Other"/>.</returns>
    public static PlaceableCategory OfStatic(TRVersion.Game version, WadStatic staticMesh)
    {
        if (Named(TrCatalog.GetStaticCategory(version, staticMesh.Id.TypeId)) is { } named)
            return named;

        return IsShatterable(version, staticMesh) ? PlaceableCategory.Shatterable : PlaceableCategory.Other;
    }

    /// <summary>
    /// Tells whether a static mesh shatters in the game: as the static mesh itself says in an engine that reads it from there (<see cref="WadRules.HasShatterOnStatics"/>), as the catalog says of its slot in
    /// every other engine.
    /// </summary>
    /// <param name="version">The engine of the level.</param>
    /// <param name="staticMesh">The static mesh, as the wad that the level uses has it.</param>
    /// <returns><see langword="true"/> when it shatters.</returns>
    public static bool IsShatterable(TRVersion.Game version, WadStatic staticMesh)
        => EngineSpec.OfOrUnknown(version).Wads.HasShatterOnStatics ? staticMesh.Shatter : TrCatalog.IsStaticShatterable(version, staticMesh.Id.TypeId);

    /// <summary>Gets the name of the Tomb Engine slot that the catalog maps a moveable of a classic engine to.</summary>
    /// <param name="version">The engine of the level.</param>
    /// <param name="id">The slot id of the moveable.</param>
    /// <returns>The name of the first slot that the catalog maps it to, or <see langword="null"/> in a Tomb Engine level and when the catalog maps none.</returns>
    public static string? TombEngineSlotOf(TRVersion.Game version, uint id)
    {
        TRVersion.Game native = version.Native();

        if (EngineSpec.OfOrUnknown(native).Wads.HasTombEngineSlots || TombEngineSlotId(native, id) is not { } slot)
            return null;

        return TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, slot);
    }

    /// <summary>Gets the name of the Tomb Engine slot that the catalog maps a sprite sequence of a classic engine to.</summary>
    /// <param name="version">The engine of the level.</param>
    /// <param name="id">The slot id of the sprite sequence.</param>
    /// <returns>The name of the slot, or <see langword="null"/> in a Tomb Engine level and when the catalog maps none.</returns>
    public static string? TombEngineSpriteSlotOf(TRVersion.Game version, uint id)
    {
        TRVersion.Game native = version.Native();

        if (EngineSpec.OfOrUnknown(native).Wads.HasTombEngineSlots || TrCatalog.GetSpriteSequenceTombEngineSlot(native, id) is not { } slot)
            return null;

        return TrCatalog.GetSpriteSequenceName(TRVersion.Game.TombEngine, slot);
    }

    /// <summary>Tells what a slot is for by the naming families of the slots.</summary>
    /// <param name="name">The name of the slot, for example <c>KEY_ITEM3</c> or <c>SWITCH_TYPE1</c>.</param>
    /// <returns>The category of the family, or <see cref="PlaceableCategory.Other"/> when the name belongs to none.</returns>
    private static PlaceableCategory OfName(string name)
    {
        string[] parts = [.. s_nameSeparators.Split(name.ToUpperInvariant()).Select(static part => part.TrimEnd(s_digits)).Where(static part => part.Length > 0)];

        if (StartsWith(parts, "KEY", "ITEM"))
            return PlaceableCategory.KeyItem;

        if (StartsWith(parts, "PUZZLE", "ITEM"))
            return PlaceableCategory.PuzzleItem;

        if (StartsWith(parts, "KEY", "HOLE"))
            return PlaceableCategory.KeyHole;

        if (StartsWith(parts, "PUZZLE", "HOLE") || StartsWith(parts, "PUZZLE", "DONE"))
            return PlaceableCategory.PuzzleHole;

        if (parts.Contains("SWITCH"))
            return PlaceableCategory.Switch;

        if (parts.Any(static part => part is "DOOR" or "DOORS" or "TRAPDOOR"))
            return PlaceableCategory.Door;

        if (IsTrap(parts))
            return PlaceableCategory.Trap;

        return parts.Contains("ITEM") ? PlaceableCategory.Pickup : PlaceableCategory.Other;
    }

    // The trap family: spikes, blades, darts, rolling balls and boulders, saws, pendulums, the sword of Damocles and the hammers (a HAMMER that an ITEM follows is a pickup).
    private static bool IsTrap(string[] parts)
    {
        for (int i = 0; i < parts.Length; i++)
        {
            if (s_trapParts.Contains(parts[i]))
                return true;

            if (parts[i] == "HAMMER" && (i + 1 == parts.Length || parts[i + 1] != "ITEM"))
                return true;

            if (parts[i] == "ROLLING" && i + 1 < parts.Length && parts[i + 1] == "BALL")
                return true;
        }

        return false;
    }

    // The category that a catalog names in words, such as "Enemy" or "Key item"; a number or a word that names no category gives none.
    private static PlaceableCategory? Named(string? catalogCategory)
    {
        if (string.IsNullOrEmpty(catalogCategory) || !char.IsLetter(catalogCategory[0]))
            return null;

        string words = catalogCategory.Replace(" ", string.Empty);

        // Compared by name, because Enum.TryParse would also take a list such as "Enemy,Trap" and combine it into a value that names another category or none.
        foreach (PlaceableCategory category in Enum.GetValues<PlaceableCategory>())
        {
            if (string.Equals(words, category.ToString(), StringComparison.OrdinalIgnoreCase))
                return category;
        }

        return null;
    }

    private static uint? TombEngineSlotId(TRVersion.Game native, uint id)
    {
        if (EngineSpec.OfOrUnknown(native).Wads.HasTombEngineSlots)
            return id;

        var slots = TrCatalog.GetMoveableTombEngineSlots(native, id);

        return slots.Count > 0 ? slots[0] : null;
    }

    private static PlaceableCategory? OfProperties(uint tombEngineSlot)
    {
        string[] categories = [.. LuaPropertyCatalog.GetDefinitions(ObjectKind.Moveable, tombEngineSlot, TRVersion.Game.TombEngine).Select(static definition => definition.Category)];

        if (categories.Contains(EnemyProperties, StringComparer.OrdinalIgnoreCase))
            return PlaceableCategory.Enemy;

        if (categories.Contains(TrapProperties, StringComparer.OrdinalIgnoreCase))
            return PlaceableCategory.Trap;

        if (categories.Any(static category => category.StartsWith(VehiclePropertiesPrefix, StringComparison.OrdinalIgnoreCase)))
            return PlaceableCategory.Vehicle;

        return null;
    }

    private static bool StartsWith(string[] parts, string first, string second)
        => parts.Length >= 2 && parts[0] == first && parts[1] == second;
}
