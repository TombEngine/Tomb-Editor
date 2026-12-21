#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The cores of the Objects command group: what the commands <c>objects.*</c> run for an agent, and what the legacy commands of the menu, the toolbar and the keys call for the current selection.
/// </summary>
/// <remarks>
/// <para>
/// A method shows nothing: a state that cannot take the change throws <see cref="CommandRefusedException"/> (the legacy wrapper turns it into the old toast), and an argument that names something that does
/// not exist throws <see cref="CommandInvalidArgumentsException"/>. A method that changes the level pushes the same undo instances as the legacy command did.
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
    void Rename(ObjectInstance target, string name);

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

    /// <summary>Adds an object of a kind to a sector of a room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="itemId">The id of the moveable or the static mesh, for those kinds.</param>
    /// <param name="after">The flyby camera that a new flyby camera follows, or <see langword="null"/> for none.</param>
    /// <returns>The new object.</returns>
    ObjectInstance Add(Room room, VectorInt2 sector, AddableObjectKind kind, int? itemId, ObjectInstance? after);

    /// <summary>Places an object in a sector of a room, with the checks of the editor (no moveable in a flipped room, one ghost block a sector).</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector.</param>
    /// <param name="instance">The object, which is not part of a room yet.</param>
    void Place(Room room, VectorInt2 sector, ObjectInstance instance);

    /// <summary>Adds ghost blocks to the sectors of a region that have none and are no wall.</summary>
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
    /// <returns>The script id of the object.</returns>
    uint AssignScriptId(ObjectInstance? target);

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

    /// <summary>Sets the color of the static meshes of rooms, as one undo step.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="color">The color, or <see langword="null"/> for the ambient light of each room.</param>
    /// <returns>The number of static meshes whose color changed.</returns>
    int ColorStaticMeshes(IReadOnlyList<Room> rooms, Vector3? color);
}
