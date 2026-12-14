#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TombEditor.Composition;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The Objects command group: every legacy command of the type Objects (except the four that manage the wads and the sound catalogs of the level) plus <c>Delete</c> and <c>SelectAll</c> of the type Edit,
/// each declared under its legacy id, and the cores <c>objects.*</c> for an agent.
/// </summary>
/// <remarks>
/// <para>
/// The legacy ids are Interactive wrappers over the current selection (<see cref="ObjectLegacyCommands"/>, or the static helpers of <see cref="EditorActions"/> that delegate to <see cref="IObjectServices"/>); they
/// keep their menus, keys and toasts. The cores are Actions with explicit arguments, and one Query, <c>objects.list</c>. An object is addressed by <c>(room slot, index, fingerprint)</c> or by its script id or Lua
/// name (decision H.42): the fingerprint of the object list of the room is computed on demand, and a command that takes a stale one refuses before it changes anything.
/// </para>
/// <para>
/// <c>Delete</c> and <c>SelectAll</c> are typed Edit but belong with the objects (the survey of the commands puts them in the Objects group): <c>Delete</c> deletes the selected object and, in the 2D map, the selected rooms;
/// <c>SelectAll</c> selects rooms or sectors. They are claimed with their bodies unchanged, so only the place that declares them moves; <c>objects.delete</c> is the core of the object branch of <c>Delete</c>.
/// </para>
/// <para>
/// The commands that have a legacy id and no core are claimed too, and declared exactly as before: those that open a dialog (the trigger, the properties, the color and the transform of an object, the item group,
/// the picker of the color of static meshes), those that write the clipboard (the statistics), those that only change what the editor has selected or what it is placing (select, bookmark, locate, stamp,
/// the placement of an imported geometry) and the box volume of the selected area, which opens the event set editor after it places the volume.
/// </para>
/// </remarks>
public sealed class ObjectsCommandContributor(
    EditorAccessor editor,
    LegacyCommandStates states,
    IObjectServices objects,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(
        CommandGroupClaim.OfTypes(CommandType.Objects).Including("Delete", "SelectAll").Excluding("AddWad", "RemoveWads", "ReloadWads", "ReloadSounds"),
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
        yield return Query<ListObjectsArguments, ObjectListResult>(ObjectsCommandIds.List, "Objects.List", arguments => objects.List(arguments.Room));

        yield return Core<RotateObjectArguments, ObjectResult>(ObjectsCommandIds.Rotate, "Objects.Rotate", Rotate);
        yield return Core<MoveObjectArguments, ObjectResult>(ObjectsCommandIds.Move, "Objects.Move", Move);
        yield return Core<MoveObjectToRoomArguments, ObjectResult>(ObjectsCommandIds.MoveToRoom, "Objects.MoveToRoom", MoveToRoom);
        yield return Core<RenameObjectArguments, ObjectResult>(ObjectsCommandIds.Rename, "Objects.Rename", Rename);
        yield return Core<AddObjectArguments, ObjectResult>(ObjectsCommandIds.Add, "Objects.Add", Add);
        yield return Core<AddGhostBlocksArguments, AddGhostBlocksResult>(ObjectsCommandIds.AddGhostBlocks, "Objects.AddGhostBlocks", AddGhostBlocks);
        yield return Core<MoveLaraArguments, ObjectResult>(ObjectsCommandIds.MoveLara, "Objects.MoveLara", MoveLara);
        yield return Core<AssignScriptIdArguments, ObjectResult>(ObjectsCommandIds.AssignScriptId, "Objects.AssignScriptId", AssignScriptId);
        yield return CoreWithoutArguments(ObjectsCommandIds.GenerateLuaNames, "Objects.GenerateLuaNames", () => new GenerateLuaNamesResult(objects.GenerateLuaNames()));
        yield return Core<SplitSectorObjectArguments, ObjectResult>(ObjectsCommandIds.SplitSectorObject, "Objects.SplitSectorObject", SplitSectorObject);
        yield return Core<DeleteObjectArguments, DeleteObjectResult>(ObjectsCommandIds.Delete, "Objects.Delete", arguments => objects.Delete(objects.Resolve(arguments.Target)));
        yield return Core<ColorStaticMeshesArguments, ColorStaticMeshesResult>(ObjectsCommandIds.ColorStaticMeshes, "Objects.ColorStaticMeshes", ColorStaticMeshes);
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

        return objects.Describe(target);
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

        return objects.Describe(objects.Add(room, new VectorInt2(arguments.X, arguments.Z), arguments.Kind, arguments.ItemId, after));
    }

    private AddGhostBlocksResult AddGhostBlocks(AddGhostBlocksArguments arguments)
    {
        Room room = objects.ResolveRoom(arguments.Room);
        RectangleInt2 area = RequireArea(room, arguments.X0, arguments.Z0, arguments.X1, arguments.Z1);
        int added = objects.AddGhostBlocks(room, area);

        return new AddGhostBlocksResult(arguments.Room, ObjectList.Fingerprint(ObjectList.Of(room)), added);
    }

    private ObjectResult MoveLara(MoveLaraArguments arguments)
    {
        Room room = objects.ResolveRoom(arguments.Room);

        if (arguments.X < 0 || arguments.Z < 0 || arguments.X >= room.NumXSectors || arguments.Z >= room.NumZSectors)
            throw new CommandInvalidArgumentsException($"The sector ({arguments.X}, {arguments.Z}) is outside the room, which has {room.NumXSectors} by {room.NumZSectors} sectors.");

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

        Room room = sectored.Room ?? throw new CommandRefusedException("The object is not part of a room.", PopupType.Warning);
        RectangleInt2 area = RequireArea(room, arguments.X0, arguments.Z0, arguments.X1, arguments.Z1);

        return objects.Describe(objects.SplitSectorObject(sectored, area));
    }

    private ColorStaticMeshesResult ColorStaticMeshes(ColorStaticMeshesArguments arguments)
    {
        Room[] rooms = [.. arguments.Rooms.Distinct().Select(objects.ResolveRoom)];
        Vector3? color = arguments.Color is { } value ? new Vector3(value.R, value.G, value.B) : null;

        return new ColorStaticMeshesResult(objects.ColorStaticMeshes(rooms, color));
    }

    private CommandDescriptor Query<TArguments, TResult>(string id, string textKey, Func<TArguments, TResult> run)
        => CommandDescriptor.Create<TArguments, TResult>(id, CommandKind.Query, (arguments, _, _) => Task.FromResult(run(arguments)))
            .WithTitle(Text(textKey))
            .WithCategory(Text(CategoryKey))
            .WithDescription(Text(textKey + "Description"));

    private CommandDescriptor CoreWithoutArguments<TResult>(string id, string textKey, Func<TResult> run)
        => CommandDescriptor.Create(id, CommandKind.Action, (_, _) => Task.FromResult(InvokeWithoutArguments(run)))
            .WithTitle(Text(textKey))
            .WithCategory(Text(CategoryKey))
            .WithDescription(Text(textKey + "Description"));

    private static TResult InvokeWithoutArguments<TResult>(Func<TResult> run)
    {
        try
        {
            return run();
        }
        catch (CommandRefusedException exception)
        {
            throw new CommandUnavailableException(exception.Message, exception);
        }
    }

    private static PositionBasedObjectInstance RequirePositioned(ObjectInstance instance)
        => instance as PositionBasedObjectInstance ?? throw new CommandRefusedException("The object has no position: it is a portal, a trigger or a ghost block.", PopupType.Info);

    private static RectangleInt2 RequireArea(Room room, int x0, int z0, int x1, int z1)
    {
        if (x0 > x1 || z0 > z1 || x0 < 0 || z0 < 0 || x1 >= room.NumXSectors || z1 >= room.NumZSectors)
        {
            throw new CommandInvalidArgumentsException(
                $"The area ({x0}, {z0}) to ({x1}, {z1}) is empty or outside the room, which has {room.NumXSectors} by {room.NumZSectors} sectors.");
        }

        return new RectangleInt2(x0, z0, x1, z1);
    }
}
