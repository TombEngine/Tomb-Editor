#nullable enable

using System.Collections.Generic;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Engines;

/// <summary>
/// What the moveables, static meshes, room sprites and portals of an engine can have. The property windows offer it, and the level compilers write a property only where
/// the engine reads it.
/// </summary>
public sealed record ObjectRules
{
    /// <summary>The highest activation code bits of a moveable, in every engine: five bits, one per switch.</summary>
    public const int MaxCodeBits = 31;

    /// <summary>The largest component of the tint of a moveable or a static mesh: 1 is the color of the model and 2 the brightest that the engines show.</summary>
    public const float MaxTint = 2.0f;

    /// <summary>Gets a value indicating whether a moveable has an OCB.</summary>
    public required bool HasMoveableOcb { get; init; }

    /// <summary>
    /// Gets a value indicating whether the moveables that only guide enemies and Lara, the AI objects of the catalog, are a list of their own in a level. Without it they are moveables like the others.
    /// </summary>
    public required bool HasAiObjects { get; init; }

    /// <summary>
    /// Gets a value indicating whether a tilted bridge slopes in the direction that it is turned to, whatever the angle. Otherwise it slopes along X or Z: one that is turned by exactly 0, 90 or 180
    /// degrees is high at the greater X, the lower Z or the lower X, and by any other angle at the greater Z.
    /// </summary>
    public required bool HasBridgesOfAnyAngle { get; init; }

    /// <summary>
    /// Gets where a tilted bridge that is high at the greater X or Z reaches the height of its object, in units on that axis of the sector. TR4 and TR5 count from the last unit of the sector, 1023
    /// (<c>GetOffset</c>, <c>game/objects.cpp</c>), so in the middle of the sector their bridge goes down 127 units for a tilt of one click and not 128, and what is put there at 128 falls through.
    /// </summary>
    public required int BridgeEdge { get; init; }

    /// <summary>
    /// Gets the moveables whose joint 14 moves the holster on the back of Lara instead of her head: some of her weapon animations. The compiler leaves this joint out when it moves the joints of an
    /// animation to those of her skin. Nothing in a wad tells it, so the slots are named here.
    /// </summary>
    public required IReadOnlyList<uint> SlotsWithHolsterForHead { get; init; }

    /// <summary>Gets the slot of the teeth spikes when the game places and turns them by their OCB, and <see langword="null"/> when they stand like any other moveable.</summary>
    public required uint? TeethSpikesSlot { get; init; }

    /// <summary>Gets the moveables that do nothing until something sets them off, as the sources of the engine tell.</summary>
    public required SleepingMoveables SleepingMoveables { get; init; }

    /// <summary>Gets the doors, trapdoors and boulders whose way of moving is known, as the sources of the engine tell.</summary>
    public required OpeningMoveables OpeningMoveables { get; init; }

    /// <summary>Gets the highest slot that the game has a place for a static mesh in, or <see langword="null"/> where no such limit is known (<see cref="TombLib.LevelData.Analysis.StaticSlots"/>).</summary>
    public uint? MaxStaticSlot { get; init; }

    /// <summary>Gets the moveables that send out fire or smoke, and its sprites.</summary>
    public required EmitterRules Emitters { get; init; }

    /// <summary>Gets a value indicating whether a static mesh has an OCB, which holds its flags (collision, glass, shatter) and its scale.</summary>
    public required bool HasStaticOcb { get; init; }

    /// <summary>Gets a value indicating whether a static mesh has a scale of its own, beside any scale in its OCB.</summary>
    public required bool HasStaticScale { get; init; }

    /// <summary>Gets a value indicating whether a moveable keeps a rotation about X and a roll. Without it a moveable turns about Y only.</summary>
    public required bool HasMoveableTilt { get; init; }

    /// <summary>Gets a value indicating whether every moveable and static mesh takes a tint. Without it only one that is lit by its vertex colors does.</summary>
    public required bool HasTintOnEveryMesh { get; init; }

    /// <summary>Gets a value indicating whether the tint of a moveable or a static mesh is multiplied by the light of the room. Without it the model has the light of the room alone.</summary>
    public required bool MixesTintWithRoomLight { get; init; }

    /// <summary>Gets a value indicating whether a moveable that takes a tint is drawn in the tint alone, without the light of the room.</summary>
    public required bool TintReplacesRoomLight { get; init; }

    /// <summary>Gets a value indicating whether the flag of a moveable that clears its body in the classic engines keeps it out of the mirrors.</summary>
    public required bool HasNoReflectionFlag { get; init; }

    /// <summary>Gets a value indicating whether the script can name several objects as one group (<c>ItemGroup</c>).</summary>
    public required bool HasItemGroups { get; init; }

    /// <summary>Gets a value indicating whether pickups are drawn as sprites, which take a tint whatever their mesh is.</summary>
    public required bool HasSpritePickups { get; init; }

    /// <summary>
    /// Gets a value indicating whether the game draws a pickup with the light that the level file has for it, also when that is the mark for "no light of its own", which gives it wrong colors.
    /// A pickup without a tint then gets the light 1.0 in the level file.
    /// </summary>
    public bool NeedsLightForSpritePickups { get; init; }

    /// <summary>Gets a value indicating whether a room can have sprites.</summary>
    public required bool HasRoomSprites { get; init; }

    /// <summary>Gets what the game makes of the color of a room sprite. The level file holds the color either way.</summary>
    public required RoomSpriteTint RoomSpriteTint { get; init; }

    /// <summary>Gets a value indicating whether a room can hold volumes, which run event sets when something enters or leaves them. The triggers are the classic way to do so there, and the editor calls them that.</summary>
    public required bool HasVolumes { get; init; }

    /// <summary>
    /// Gets a value indicating whether an imported geometry can have its transparent parts cut out by an alpha test instead of blended (<see cref="ImportedGeometryInstance.UseAlphaTestInsteadOfAlphaBlend"/>).
    /// </summary>
    public required bool HasAlphaTestOfImportedGeometry { get; init; }

    /// <summary>Gets a value indicating whether a portal can be a classic mirror.</summary>
    public required bool HasPortalMirror { get; init; }

    /// <summary>
    /// Gets a value indicating whether the game knows the objects of a level by their script IDs: its level file has a table of them, and the script and the triggers name objects by them. An object
    /// gets an ID there when it comes into the level: when it is placed, pasted or copied, or when the level is changed to such an engine. Its name and its context menu show the ID. In the other
    /// engines nothing reads the ID, so an object gets none. An ID that a level of TR4 has from before stays in its project file.
    /// </summary>
    public required bool HasScriptIds { get; init; }

    /// <summary>
    /// Gets a value indicating whether objects have Lua names. A moveable can be given one, and every object that has one shows it; whether the other objects can be given one too is
    /// <see cref="HasLuaNamesOnEveryObject"/>.
    /// </summary>
    public required bool HasLuaNames { get; init; }

    /// <summary>Gets a value indicating whether the other objects, such as cameras and volumes, can be given a Lua name too.</summary>
    public required bool HasLuaNamesOnEveryObject { get; init; }

    /// <summary>Gets a value indicating whether moveables and static meshes have the Lua properties of a property catalog.</summary>
    public required bool HasLuaProperties { get; init; }

    /// <summary>
    /// Gets a value indicating whether a moveable has the Lua properties of the slot that it stands in for by the catalog (<see cref="TrCatalog.GetSubstituteID"/>), and not those of its own slot.
    /// </summary>
    public required bool HasLuaPropertiesOfSubstitute { get; init; }
}
