#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.LevelSetup;
using TombEditor.Commands.Placeables;
using TombEditor.Composition;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF.Services.Abstract;
using static System.FormattableString;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The Objects command group: every interactive command of the type Objects (except the four that manage the wads and the sound catalogs of the level, which the LevelSetup group claims) plus the object
/// commands of the type Edit (<c>Delete</c>, <c>SelectAll</c>, the deletes of every object, trigger or light of the selected rooms, the delete of the missing objects and the search and replace of
/// objects), each declared under its interactive id, and the cores <c>objects.*</c> for an agent.
/// </summary>
/// <remarks>
/// <para>
/// The interactive ids are Interactive wrappers over the current selection (<see cref="ObjectInteractiveCommands"/>, which calls a core or a service of the objects); they
/// keep their menus, keys and toasts. The cores are Actions with explicit arguments, and two Queries, <c>objects.list</c> and <c>objects.get</c>. An object is addressed by <c>(room slot, index, fingerprint)</c> or by its script id or Lua
/// name: the fingerprint of the object list of the room is computed on demand, and a command that takes a stale one refuses before it changes anything.
/// </para>
/// <para>
/// <c>Delete</c> and <c>SelectAll</c> are typed Edit but belong with the objects (they are in the Objects group): <c>Delete</c> deletes the selected object and, in the 2D map, the selected rooms;
/// <c>SelectAll</c> selects rooms or sectors. They are claimed with their bodies unchanged, so only the place that declares them moves; <c>objects.delete</c> is the core of the object branch of <c>Delete</c>.
/// The deletes of every object, trigger or light of the selected rooms and of the missing objects ask before they delete, so they have no core; the search and replace opens its window, and an
/// agent replaces objects with <c>objects.replace</c>.
/// </para>
/// <para>
/// The commands that have an interactive id and no core are claimed too, and declared exactly as before: those that open a dialog (the trigger, the properties, the color and the transform of an object, the item group,
/// the picker of the color of static meshes), those that write the clipboard (the statistics), those that only change what the editor has selected or what it is placing (select, bookmark, locate, stamp,
/// the placement of an imported geometry) and the box volume of the selected area, which opens the event set editor after it places the volume.
/// </para>
/// </remarks>
public sealed class ObjectsCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    IObjectServices objects,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(
        CommandGroupClaim.OfTypes(CommandType.Objects)
            .Including("Delete", "SelectAll", "DeleteMissingObjects", "DeleteAllObjects", "DeleteAllTriggers", "DeleteAllLights", "SearchAndReplaceObjects")
            .Excluding([.. LevelSetupCommandContributor.InteractiveCommandIds]),
        editor,
        states,
        text,
        getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "objects";

    /// <inheritdoc />
    protected override string CategoryKey => "Objects.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<ListObjectsArguments, ObjectListResult>(ObjectsCommandIds.List, "Objects.List", objects.List);
        yield return Query<GetObjectArguments, ObjectDetailsResult>(ObjectsCommandIds.Get, "Objects.Get", arguments => objects.Get(objects.Resolve(arguments.Target)));

        yield return Core<RotateObjectArguments, ObjectResult>(ObjectsCommandIds.Rotate, "Objects.Rotate", Rotate);
        yield return Core<MoveObjectArguments, ObjectResult>(ObjectsCommandIds.Move, "Objects.Move", Move);
        yield return Core<MoveObjectToRoomArguments, ObjectResult>(ObjectsCommandIds.MoveToRoom, "Objects.MoveToRoom", MoveToRoom);
        yield return Core<RenameObjectArguments, ObjectResult>(ObjectsCommandIds.Rename, "Objects.Rename", Rename);
        yield return Core<AddObjectArguments, ObjectResult>(ObjectsCommandIds.Add, "Objects.Add", Add);
        yield return Core<AddGhostBlocksArguments, AddGhostBlocksResult>(ObjectsCommandIds.AddGhostBlocks, "Objects.AddGhostBlocks", AddGhostBlocks);
        yield return Core<MoveLaraArguments, ObjectResult>(ObjectsCommandIds.MoveLara, "Objects.MoveLara", MoveLara);
        yield return Core<AssignScriptIdArguments, ObjectResult>(ObjectsCommandIds.AssignScriptId, "Objects.AssignScriptId", AssignScriptId);
        yield return Core(ObjectsCommandIds.GenerateLuaNames, "Objects.GenerateLuaNames", () => new GenerateLuaNamesResult(objects.GenerateLuaNames()));
        yield return Core<SplitSectorObjectArguments, ObjectResult>(ObjectsCommandIds.SplitSectorObject, "Objects.SplitSectorObject", SplitSectorObject);
        yield return Core<DeleteObjectArguments, DeleteObjectResult>(ObjectsCommandIds.Delete, "Objects.Delete", arguments => objects.Delete(objects.Resolve(arguments.Target)));
        yield return Core<ColorStaticMeshesArguments, ColorStaticMeshesResult>(ObjectsCommandIds.ColorStaticMeshes, "Objects.ColorStaticMeshes", ColorStaticMeshes);
        yield return Core<EditObjectArguments, ObjectEditResult>(ObjectsCommandIds.Edit, "Objects.Edit", Edit);
        yield return Core<DuplicateObjectArguments, DuplicateObjectResult>(ObjectsCommandIds.Duplicate, "Objects.Duplicate", Duplicate);
        yield return Core<ReplaceObjectsArguments, ReplaceObjectsResult>(ObjectsCommandIds.Replace, "Objects.Replace", Replace);
        yield return Query<GetLuaPropertiesArguments, LuaPropertiesResult>(ObjectsCommandIds.GetLuaProperties, "Objects.GetLuaProperties", arguments => objects.GetLuaProperties(objects.Resolve(arguments.Target)));
        yield return Core<SetLuaPropertiesArguments, SetLuaPropertiesResult>(ObjectsCommandIds.SetLuaProperties, "Objects.SetLuaProperties", SetLuaProperties);
    }

    private ObjectResult Rotate(RotateObjectArguments arguments)
    {
        if (arguments.Degrees == 0.0f)
            throw new CommandInvalidArgumentsException("The angle is zero; give degrees.");

        ObjectInstance target = objects.Resolve(arguments.Target);

        objects.Rotate(target, arguments.Axis, arguments.Degrees);

        return objects.Describe(target);
    }

    private ObjectResult Move(MoveObjectArguments arguments)
    {
        if (arguments.X == 0.0f && arguments.Y == 0.0f && arguments.Z == 0.0f)
            throw new CommandInvalidArgumentsException("The distance is zero; give x, y or z.");

        PositionBasedObjectInstance target = RequirePositioned(objects.Resolve(arguments.Target));

        objects.Move(target, new Vector3(arguments.X, arguments.Y, arguments.Z));

        ObjectResult result = objects.Describe(target);

        return IsInItsRoom(target) ? result : result with
        {
            Notes =
            [
                Invariant($"The object is outside its room now: x {target.Position.X:0}, y {target.Position.Y:0}, z {target.Position.Z:0}, relative to the room. x, y and z of objects.move are a distance, not the new place. Move it back by the opposite distance (or undo), unless it is meant to be there.")
            ]
        };
    }

    // An object may be sunk a little into the floor or stand out of the ceiling, as many statics are.
    private static bool IsInItsRoom(PositionBasedObjectInstance target)
    {
        const float Margin = Level.FullClickHeight;

        Room room = target.Room;
        Vector3 position = target.Position;

        return position.X >= 0.0f && position.X <= room.NumXSectors * Level.SectorSizeUnit
            && position.Z >= 0.0f && position.Z <= room.NumZSectors * Level.SectorSizeUnit
            && position.Y >= room.GetLowestCorner() - Margin && position.Y <= room.GetHighestCorner() + Margin;
    }

    private ObjectResult MoveToRoom(MoveObjectToRoomArguments arguments)
    {
        PositionBasedObjectInstance target = RequirePositioned(objects.Resolve(arguments.Target));
        Room room = objects.ResolveRoom(arguments.Room);

        objects.MoveToRoom(target, room);

        return objects.Describe(target);
    }

    private ObjectResult Rename(RenameObjectArguments arguments)
    {
        ObjectInstance target = objects.Resolve(arguments.Target);

        objects.Rename(target, arguments.Name);

        return objects.Describe(target);
    }

    private ObjectResult Add(AddObjectArguments arguments)
    {
        Room room = objects.ResolveRoom(arguments.Room);
        ObjectInstance? after = arguments.After is { } target ? objects.Resolve(target) : null;

        ObjectInstance added = objects.Add(room, new VectorInt2(arguments.X, arguments.Z), arguments.Kind, arguments.ItemId, after);

        return objects.Describe(added) with { Hint = ObjectDescriber.HintOf(room.Level.Settings.GameVersion, added) };
    }

    private AddGhostBlocksResult AddGhostBlocks(AddGhostBlocksArguments arguments)
    {
        Room room = objects.ResolveRoom(arguments.Room);
        RectangleInt2 area = arguments.Area.ToArea(arguments.Room, room);
        int added = objects.AddGhostBlocks(room, area);

        return new AddGhostBlocksResult(arguments.Room, ObjectList.Fingerprint(ObjectList.Of(room)), added);
    }

    private ObjectResult MoveLara(MoveLaraArguments arguments)
    {
        Room room = objects.ResolveRoom(arguments.Room);

        RoomSectors.EnsureInside(room, arguments.X, arguments.Z);

        return objects.Describe(objects.MoveLara(room, new VectorInt2(arguments.X, arguments.Z)));
    }

    private ObjectResult AssignScriptId(AssignScriptIdArguments arguments)
    {
        ObjectInstance target = objects.Resolve(arguments.Target);

        objects.AssignScriptId(target);

        return objects.Describe(target);
    }

    private ObjectResult SplitSectorObject(SplitSectorObjectArguments arguments)
    {
        ObjectInstance target = objects.Resolve(arguments.Target);

        if (target is not SectorBasedObjectInstance sectored)
            throw new CommandRefusedException("Only a portal, a trigger or a ghost block can be split.", PopupType.Info);

        return objects.Describe(objects.SplitSectorObject(sectored, arguments.Area));
    }

    private ColorStaticMeshesResult ColorStaticMeshes(ColorStaticMeshesArguments arguments)
    {
        Room[] rooms = [.. arguments.Rooms.Distinct().Select(objects.ResolveRoom)];
        Vector3? color = arguments.Color is { } value ? new Vector3(value.R, value.G, value.B) : null;

        return new ColorStaticMeshesResult(objects.ColorStaticMeshes(rooms, color));
    }

    private ObjectEditResult Edit(EditObjectArguments arguments)
    {
        ObjectInstance target = objects.Resolve(arguments.Target);
        TriangleGuard triangles = TriangleGuard.Of(target.Room.Level, arguments.AllowTriangles);
        IReadOnlyList<string> changed = objects.Edit(target, arguments, triangles);

        return new ObjectEditResult(objects.Get(target), changed, target is GhostBlockInstance ghostBlock ? DiagonalStepNotes.Of(ghostBlock) : null, triangles.Made);
    }

    private SetLuaPropertiesResult SetLuaProperties(SetLuaPropertiesArguments arguments)
    {
        ObjectInstance target = objects.Resolve(arguments.Target);
        IReadOnlyList<string> changed = objects.SetLuaProperties(target, arguments.Values);

        return new SetLuaPropertiesResult(objects.GetLuaProperties(target), changed);
    }

    private DuplicateObjectResult Duplicate(DuplicateObjectArguments arguments)
    {
        if (arguments.Placements is not { Count: > 0 } placements)
            throw new CommandInvalidArgumentsException("Give at least one placement.");

        if (placements.Count > DuplicateObjectArguments.MaxPlacements)
            throw new CommandInvalidArgumentsException($"Give at most {DuplicateObjectArguments.MaxPlacements} placements in one call; this call gave {placements.Count}.");

        ObjectInstance target = objects.Resolve(arguments.Target);

        if (target is not PositionBasedObjectInstance source)
            throw new CommandRefusedException("Only an object with a position can be copied; a portal, a trigger or a ghost block cannot.", PopupType.Info);

        var resolved = new List<ObjectCopyPlacement>(placements.Count);

        foreach (DuplicatePlacement placement in placements)
        {
            Room room = objects.ResolveRoom(placement.Room);

            RoomSectors.EnsureInside(placement.Room, room, placement.X, placement.Z);
            resolved.Add(new ObjectCopyPlacement(room, new VectorInt2(placement.X, placement.Z), placement.Height));
        }

        IReadOnlyList<PositionBasedObjectInstance> copies = objects.Duplicate(source, resolved);

        // The copies are described after the last is placed, so that every fingerprint is that of the final list of its room.
        return new DuplicateObjectResult([.. copies.Select(objects.Describe)]);
    }

    private ReplaceObjectsResult Replace(ReplaceObjectsArguments arguments)
    {
        if (arguments.From < 0 || arguments.To < 0)
            throw new CommandInvalidArgumentsException("The ids of the items must not be negative.");

        if (arguments.From == arguments.To)
            throw new CommandInvalidArgumentsException($"from and to are both {arguments.From}; give the id that takes its place.");

        Room[]? rooms = arguments.Rooms is { } slots ? [.. slots.Distinct().Select(objects.ResolveRoom)] : null;
        ObjectReplacement replacement = objects.ReplaceItems(arguments.Kind == ReplaceableItemKind.Static, (uint)arguments.From, (uint)arguments.To, rooms, arguments.Ocb);

        (IReadOnlyList<ObjectInstance> listed, int more) = AnswerPage.Take(replacement.Replaced, 0, ReplaceObjectsResult.MaxListedObjects, ReplaceObjectsResult.MaxListedObjects);

        return new ReplaceObjectsResult(replacement.Replaced.Count, replacement.Rooms, [.. listed.Select(objects.Describe)], more);
    }

    private static PositionBasedObjectInstance RequirePositioned(ObjectInstance instance)
        => instance as PositionBasedObjectInstance ?? throw new CommandRefusedException("The object has no position: it is a portal, a trigger or a ghost block.", PopupType.Info);
}
