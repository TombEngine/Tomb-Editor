#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The cores of the Objects command group: what the commands <c>objects.*</c> run for an agent, and what the interactive commands of the menu, the toolbar and the keys call for the current selection.
/// </summary>
/// <remarks>
/// <para>
/// A method shows nothing: a state that cannot take the change throws <see cref="CommandRefusedException"/> (the interactive wrapper turns it into the old toast), and an argument that names something that does
/// not exist throws <see cref="CommandInvalidArgumentsException"/>. A method that changes the level pushes the same undo instances as the interactive command did.
/// </para>
/// <para>
/// Addressing: an object is named by the slot of its room, its index in the object list of the room and the fingerprint of that list, or by its script id or its Lua name.
/// </para>
/// </remarks>
public interface IObjectServices
{
    /// <summary>Lists the objects of a room.</summary>
    /// <param name="room">The slot of the room.</param>
    /// <returns>The objects with their indexes and the fingerprint of the list.</returns>
    ObjectListResult List(int room);

    /// <summary>Finds the room of a slot.</summary>
    /// <param name="slot">The slot in the room list of the level.</param>
    /// <returns>The room.</returns>
    Room ResolveRoom(int slot);

    /// <summary>Finds the object that an address names, and refuses an address that the room list outdated.</summary>
    /// <param name="target">The address.</param>
    /// <returns>The object.</returns>
    ObjectInstance Resolve(ObjectTarget target);

    /// <summary>Describes an object by its current address, with the fingerprint of the list of its room.</summary>
    /// <param name="instance">The object, which must be part of a room.</param>
    /// <returns>The description.</returns>
    ObjectResult Describe(ObjectInstance instance);

    /// <summary>Reads an object in full: its address, and every value of its kind (the OCB, the Lua name, the color, the flags, the settings of a light, the target of a trigger and so on).</summary>
    /// <param name="instance">The object, which must be part of a room.</param>
    /// <returns>The answer of <c>objects.get</c>.</returns>
    ObjectDetailsResult Get(ObjectInstance instance);

    /// <summary>Tells whether an object turns around an axis.</summary>
    /// <param name="target">The object.</param>
    /// <param name="axis">The axis.</param>
    /// <returns><see langword="true"/> when the object has that rotation.</returns>
    bool CanRotate(ObjectInstance target, ObjectRotationAxis axis);

    /// <summary>Rotates an object.</summary>
    /// <param name="target">The object.</param>
    /// <param name="axis">The axis.</param>
    /// <param name="degrees">The angle to add, in degrees.</param>
    void Rotate(ObjectInstance target, ObjectRotationAxis axis, float degrees);

    /// <summary>Moves an object; it may leave its room, as the move commands always let it.</summary>
    /// <param name="target">The object.</param>
    /// <param name="delta">The distance in world units.</param>
    void Move(PositionBasedObjectInstance target, Vector3 delta);

    /// <summary>Moves an object to another room.</summary>
    /// <param name="target">The object.</param>
    /// <param name="room">The room that receives it, or <see langword="null"/> for none (a refusal).</param>
    void MoveToRoom(PositionBasedObjectInstance target, Room? room);

    /// <summary>Sets the Lua name of an object.</summary>
    /// <param name="target">The object.</param>
    /// <param name="name">The name; empty clears it.</param>
    /// <param name="withUndoStep">Whether the change is an undo step. The commands of an agent make one, so a batch can take the name back; the rename of the editor makes none.</param>
    void Rename(ObjectInstance target, string name, bool withUndoStep = false);

    /// <summary>Refuses a kind of object that the game version of the level does not have.</summary>
    /// <param name="kind">The kind.</param>
    void EnsureCanAdd(AddableObjectKind kind);

    /// <summary>Starts the placement mode of the editor for a kind of object, as the Add commands do: the user then clicks a sector.</summary>
    /// <param name="kind">The kind; not a moveable or a static mesh (see <see cref="BeginItemPlacement"/>).</param>
    void BeginPlacement(AddableObjectKind kind);

    /// <summary>Starts the placement mode of the editor for the item that is chosen in the item browser.</summary>
    void BeginItemPlacement();

    /// <summary>Gets the item that is chosen in the item browser.</summary>
    /// <returns>The item.</returns>
    ItemType GetChosenItem();

    /// <summary>Adds an object of a kind to a sector of a room, as one undo step with the flyby cameras that a new one renumbers.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="itemId">The id of the moveable or the static mesh, for those kinds.</param>
    /// <param name="after">The flyby camera that a new flyby camera follows, or <see langword="null"/> for none.</param>
    /// <returns>The new object.</returns>
    ObjectInstance Add(Room room, VectorInt2 sector, AddableObjectKind kind, int? itemId, ObjectInstance? after);

    /// <summary>Places an object in a sector of a room, with the checks of the editor (no moveable in a flipped room, one ghost block a sector and none in a full wall).</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector.</param>
    /// <param name="instance">The object, which is not part of a room yet.</param>
    void Place(Room room, VectorInt2 sector, ObjectInstance instance);

    /// <summary>Adds ghost blocks to the sectors of a region that have none and are no full wall.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors, in the coordinates of the room.</param>
    /// <returns>The number of ghost blocks that were added.</returns>
    int AddGhostBlocks(Room room, SectorRegion region);

    /// <summary>Puts the Lara object in a sector: it moves the one of the level, or adds one.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector.</param>
    /// <returns>The Lara object.</returns>
    MoveableInstance MoveLara(Room room, VectorInt2 sector);

    /// <summary>Gives an object a script id when it has none.</summary>
    /// <param name="target">The object, or <see langword="null"/> when nothing is selected (a refusal).</param>
    /// <param name="withUndoStep">Whether the change is an undo step. The commands of an agent make one, so a batch can take the id back; the command of the editor makes none.</param>
    /// <returns>The script id of the object.</returns>
    uint AssignScriptId(ObjectInstance? target, bool withUndoStep = false);

    /// <summary>Gives every object that supports a Lua name and has none a generated name, as one undo step.</summary>
    /// <returns>The number of objects that were offered a name.</returns>
    int GenerateLuaNames();

    /// <summary>Splits a sector based object at the border of an area: the part inside the area becomes an object of its own.</summary>
    /// <param name="target">The object.</param>
    /// <param name="area">The area, in the sectors of the room of the object.</param>
    /// <returns>The new object: the piece inside the area.</returns>
    SectorBasedObjectInstance SplitSectorObject(SectorBasedObjectInstance target, RectangleInt2 area);

    /// <summary>Splits a sector based object at the border of an area that an agent gave: the area is checked against the room of the object first.</summary>
    /// <param name="target">The object.</param>
    /// <param name="area">The area, in the sectors of the room of the object.</param>
    /// <returns>The new object: the piece inside the area.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The area is empty or not inside the room.</exception>
    SectorBasedObjectInstance SplitSectorObject(SectorBasedObjectInstance target, SectorRect area);

    /// <summary>Deletes an object without asking, with the triggers that point at it.</summary>
    /// <param name="target">The object.</param>
    /// <returns>The room that held it and the number of triggers that went with it.</returns>
    DeleteObjectResult Delete(ObjectInstance target);

    /// <summary>Changes the property values of one object, as its property window does: the values that the arguments give, checked against the kind of the object and the game version first.</summary>
    /// <param name="target">The object.</param>
    /// <param name="arguments">The values; a value that is left out stays as it is.</param>
    /// <returns>The names of the values that changed.</returns>
    IReadOnlyList<string> Edit(ObjectInstance target, EditObjectArguments arguments);

    /// <summary>Reads the Lua properties of a moveable or a static mesh, as the item properties panel lists them.</summary>
    /// <param name="target">The object.</param>
    /// <returns>The object with every property that the catalog of its slot defines.</returns>
    /// <exception cref="CommandRefusedException">The object is not a moveable or a static mesh, or the game version has no Lua properties.</exception>
    LuaPropertiesResult GetLuaProperties(ObjectInstance target);

    /// <summary>Sets Lua properties of a moveable or a static mesh as one undo step; every value is checked before any changes.</summary>
    /// <param name="target">The object.</param>
    /// <param name="changes">The properties to set, a value of <see langword="null"/> resetting one to its default.</param>
    /// <returns>The names of the properties whose value changed; empty when nothing changed, and then no undo step was made.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">A name is unknown or given twice, or a value does not fit its property.</exception>
    /// <exception cref="CommandRefusedException">The object or the game version has no Lua properties, or a nonzero OCB overrides a property.</exception>
    IReadOnlyList<string> SetLuaProperties(ObjectInstance target, IReadOnlyList<LuaPropertyChange>? changes);

    /// <summary>Places copies of an object, with all its properties, in sectors of rooms, as Stamp does; the triggers that point at the object are not copied.</summary>
    /// <param name="source">The object to copy.</param>
    /// <param name="placements">Where the copies go; every placement is checked before the first copy is placed.</param>
    /// <returns>The copies, in the order of the placements.</returns>
    IReadOnlyList<PositionBasedObjectInstance> Duplicate(PositionBasedObjectInstance source, IReadOnlyList<ObjectCopyPlacement> placements);

    /// <summary>Replaces the objects of rooms that match a source with a destination, as Search and replace objects does: each keeps its position, rotation and triggers.</summary>
    /// <param name="rooms">The rooms to search; a <see langword="null"/> entry is skipped.</param>
    /// <param name="source">What to search for.</param>
    /// <param name="destination">What the matches become.</param>
    /// <param name="searchProperties">Whether a match must have the secondary property of the source too (the OCB of an item, the color of a light).</param>
    /// <param name="replaceProperties">Whether the secondary property of the destination is copied too.</param>
    /// <returns>The objects that changed and the number of rooms that held them.</returns>
    ObjectReplacement Replace(IEnumerable<Room?> rooms, IReplaceable source, IReplaceable destination, bool searchProperties, bool replaceProperties);

    /// <summary>Replaces every moveable or static mesh of one id with another id, keeping the OCB and the other properties of each.</summary>
    /// <param name="isStatic">Whether static meshes are replaced, not moveables.</param>
    /// <param name="from">The id that is replaced.</param>
    /// <param name="to">The id that takes its place; an id that the wads lack makes missing objects, as <see cref="Add"/> does.</param>
    /// <param name="rooms">The rooms to search, or <see langword="null"/> for every room.</param>
    /// <param name="ocb">Only the objects that have this OCB, or <see langword="null"/> for any.</param>
    /// <returns>The objects that changed and the number of rooms that held them.</returns>
    ObjectReplacement ReplaceItems(bool isStatic, uint from, uint to, IReadOnlyList<Room>? rooms, int? ocb);

    /// <summary>Sets the color of the static meshes of rooms, as one undo step.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="color">The color, or <see langword="null"/> for the ambient light of each room.</param>
    /// <returns>The number of static meshes whose color changed.</returns>
    int ColorStaticMeshes(IReadOnlyList<Room> rooms, Vector3? color);
}

/// <summary>Where <see cref="IObjectServices.Duplicate"/> puts one copy.</summary>
/// <param name="Room">The room.</param>
/// <param name="Sector">The sector, in the coordinates of the room.</param>
/// <param name="Height">The height above the middle of the floor of the sector, in world units.</param>
public sealed record ObjectCopyPlacement(Room Room, VectorInt2 Sector, float Height);

/// <summary>What <see cref="IObjectServices.Replace"/> changed.</summary>
/// <param name="Replaced">The objects that changed.</param>
/// <param name="Rooms">The number of rooms that held them.</param>
public sealed record ObjectReplacement(IReadOnlyList<ObjectInstance> Replaced, int Rooms);
