#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Placeables;

namespace TombEditor.Commands.Placeables;

/// <summary>An object that the loaded wads of the level offer to place.</summary>
/// <param name="Kind">The kind of the object.</param>
/// <param name="ItemId">The slot id of the object.</param>
/// <param name="Name">The name of the slot in the catalog of the engine.</param>
/// <param name="Category">What the object is for.</param>
/// <param name="CatalogCategory">The category that the engine catalog gives the slot.</param>
/// <param name="TombEngineSlot">The Tomb Engine slot that the catalog maps the object to.</param>
/// <param name="Wad">The index of the wad that the level takes the object from.</param>
/// <param name="WadCount">How many loaded wads have the object.</param>
/// <param name="Frames">The number of sprites of a sprite sequence.</param>
/// <param name="Size">The size of a moveable or a static mesh, or <see langword="null"/>.</param>
/// <param name="Mesh">The name of the mesh of a static mesh, or <see langword="null"/>.</param>
/// <param name="Purpose">What a moveable is for, from the object handbook, or <see langword="null"/>.</param>
public sealed record PlaceableEntry(
    [property: Description("The kind of the object: moveable, static or spriteSequence. Sprite sequences are listed for information only, because objects.add kind sprite cannot choose the sequence or the frame.")] PlaceableKind Kind,
    [property: Description("The slot id of the object in its kind: the itemId that objects.add takes to place a moveable or a static mesh, and the itemId that objects.get answers for a placed one.")] uint ItemId,
    [property: Description("The name of the slot in the catalog of the engine of the level, for example KEY_ITEM1, or a description such as \"Small medipack\" in the catalogs of TR1 to TR3.")] string Name,
    [property: Description("What the object is for, read from the engine catalog and the property catalog of Tomb Engine: lara, enemy, pickup, keyItem, puzzleItem, keyHole, puzzleHole, switch, door, trap, vehicle, aiObject (an invisible marker that steers enemies), shatterable (a static mesh that breaks), internal (used by the engine, not placed in rooms) or other. The category that the engine catalog gives the slot comes first when it names one of these. An enemy that neither catalog describes is other, and so is a trap that neither catalog describes unless the name of its slot is in a trap family (spikes, blades, darts, rolling balls and boulders, saws, pendulums, hammers).")] PlaceableCategory Category,
    [property: Description("The category that the engine catalog itself gives the slot, as the content browser shows it, or null when it gives none.")] string? CatalogCategory,
    [property: Description("The Tomb Engine slot that the catalog maps the object of a classic engine to, for example DOOR_TYPE1, or null in a Tomb Engine level and when the catalog maps none. The category is read from this slot.")] string? TombEngineSlot,
    [property: Description("The index of the wad that the level takes the object from (the first loaded wad that has it), as level.summary lists the wads.")] int Wad,
    [property: Description("How many loaded wads have the object; the level uses the one of the first of them.")] int WadCount,
    [property: Description("The number of sprites of a sprite sequence, or null for a moveable or a static mesh.")] int? Frames,
    [property: Description("The size of a static mesh, and of a moveable in its first key frame; left out for an object without a mesh.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    MeasuredSize? Size = null,
    [property: Description("The name of the mesh of a static mesh; left out when there is none.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Mesh = null,
    [property: Description("What a moveable is for, in a few words; left out when it is not described for the engine. placeables.describe tells the rest.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Purpose = null);

/// <summary>The number of objects of the loaded wads in one category.</summary>
/// <param name="Category">The category.</param>
/// <param name="Count">The number of objects.</param>
public sealed record PlaceableCategoryCount(
    [property: Description("The category.")] PlaceableCategory Category,
    [property: Description("The number of objects of the loaded wads in the category, of every kind, whatever the filters.")] int Count);

/// <summary>What <c>placeables.list</c> answers: one page of the objects that match the filters.</summary>
/// <param name="Engine">The game version of the level.</param>
/// <param name="Objects">The objects of the page.</param>
/// <param name="Total">The number of objects that match the filters.</param>
/// <param name="Offset">The offset of the first object of the page among the matches.</param>
/// <param name="Remaining">The number of matching objects after the page.</param>
/// <param name="Categories">The number of objects of the loaded wads in each category.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record PlaceableListResult(
    [property: Description("The game version of the level, whose catalog names the objects: tR1 to tR5, tR1X to tR3X, trng, trngce (TRNG Community Edition, which names them as TRNG does) or tombEngine.")] TRVersion.Game Engine,
    [property: Description("The objects of this page: the moveables, then the static meshes, then the sprite sequences, each kind by slot id.")] IReadOnlyList<PlaceableEntry> Objects,
    [property: Description("The number of objects of the loaded wads that match the filters, on all pages. 0 when the level has no loaded wad.")] int Total,
    [property: Description("The position of the first object of this page among the matches, from 0.")] int Offset,
    [property: Description("The number of matching objects after this page; ask again with a larger offset to read them.")] int Remaining,
    [property: Description("The number of objects of the loaded wads in each category that has any, whatever the filters, so one answer shows what the wads hold.")] IReadOnlyList<PlaceableCategoryCount> Categories,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
