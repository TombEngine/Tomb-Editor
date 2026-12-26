#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands;

/// <summary>
/// The Rooms command group: the interactive commands of the type <see cref="CommandType.Rooms"/> under their interactive ids (Interactive wrappers), and the Action cores <c>rooms.*</c> that work on rooms
/// named by their slot in <c>Level.Rooms</c> (<see cref="RoomServices"/>).
/// </summary>
/// <remarks>
/// <para>
/// Two commands of the type are claimed by other groups: the ambient light by the Lights group, and the toggle of the classic portal mirror, which works on the selected portal, by the Sectors
/// group. The entries of the type, and the bodies of the commands that ask the user in the middle of their work, are in <see cref="RoomInteractiveCommands"/>.
/// </para>
/// <para>
/// The portal command (<c>AddPortal</c>) belongs to the Geometry group.
/// </para>
/// </remarks>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="rooms">The cores that make and move rooms, which leave the selection of the user alone, of the level that is open when a command runs.</param>
/// <param name="shapes">The cores that delete, merge, split and resize rooms, of the same level.</param>
/// <param name="properties">The cores that read rooms and change their properties, of the same level.</param>
/// <param name="selecting">The cores that select rooms, of the same level.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class RoomsCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<AgentRoomServices> rooms,
    ICurrent<RoomShapeServices> shapes,
    ICurrent<RoomPropertyServices> properties,
    ICurrent<RoomSelectionServices> selecting,
    ILocalizationService? text = null)
    : CommandGroupContributor(s_claim, runner, states, text)
{
    private static readonly CommandGroupClaim s_claim = CommandGroupClaim.OfTypes(CommandType.Rooms)
        .Excluding("EditAmbientLight", "ToggleClassicPortalMirror");

    /// <inheritdoc />
    public override string Contributor => "rooms";

    /// <inheritdoc />
    protected override string CategoryKey => "Rooms.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<RoomListResult>(RoomCommandIds.List, "Rooms.List", () => properties.Value.List());
        yield return Query<RoomArguments, RoomDetailsResult>(RoomCommandIds.Get, "Rooms.Get", arguments => properties.Value.Get(arguments));
        yield return Core<AddRoomArguments, RoomResult>(RoomCommandIds.Add, "Rooms.Add", arguments => rooms.Value.Add(arguments));
        yield return Core<DeleteRoomsArguments, DeleteRoomsResult>(RoomCommandIds.Delete, "Rooms.Delete", arguments => shapes.Value.Delete(arguments));
        yield return Core<RoomArguments, RoomResult>(RoomCommandIds.Duplicate, "Rooms.Duplicate", arguments => rooms.Value.Duplicate(arguments));
        yield return Core<MoveRoomsArguments, RoomsResult>(RoomCommandIds.Move, "Rooms.Move", arguments => rooms.Value.Move(arguments));
        yield return Core<TransformRoomsArguments, RoomsResult>(RoomCommandIds.Transform, "Rooms.Transform", arguments => rooms.Value.Transform(arguments));
        yield return Core<MergeRoomsArguments, RoomResult>(RoomCommandIds.Merge, "Rooms.Merge", arguments => shapes.Value.Merge(arguments));
        yield return Core<SplitRoomArguments, SplitRoomResult>(RoomCommandIds.Split, "Rooms.Split", arguments => shapes.Value.Split(arguments));
        yield return Core<CropRoomArguments, RoomResult>(RoomCommandIds.Crop, "Rooms.Crop", arguments => shapes.Value.Crop(arguments));
        yield return Core<ResizeRoomArguments, RoomResizeResult>(RoomCommandIds.Resize, "Rooms.Resize", arguments => shapes.Value.Resize(arguments));
        yield return Core<CreateAdjoiningRoomArguments, RoomResult>(RoomCommandIds.CreateAdjoining, "Rooms.CreateAdjoining", arguments => rooms.Value.CreateAdjoining(arguments));
        yield return Core<SetRoomFlagArguments, RoomFlagResult>(RoomCommandIds.SetFlag, "Rooms.SetFlag", arguments => properties.Value.SetFlag(arguments));
        yield return Core<EditRoomArguments, RoomEditResult>(RoomCommandIds.Edit, "Rooms.Edit", arguments => properties.Value.Edit(arguments));
        yield return Core<RenameRoomArguments, RoomResult>(RoomCommandIds.Rename, "Rooms.Rename", arguments => properties.Value.Rename(arguments));
        yield return Core<RoomsArguments, RoomsResult>(RoomCommandIds.SelectConnected, "Rooms.SelectConnected", arguments => selecting.Value.SelectConnected(arguments));
        yield return Core<SelectRoomsWhereArguments, RoomsResult>(RoomCommandIds.SelectWhere, "Rooms.SelectWhere", arguments => selecting.Value.SelectWhere(arguments));
        yield return Core<SelectRoomsByTagsArguments, RoomsResult>(RoomCommandIds.SelectByTags, "Rooms.SelectByTags", arguments => selecting.Value.SelectByTags(arguments));
        yield return Core<RoomArguments, RoomResult>(RoomCommandIds.SwitchFlip, "Rooms.SwitchFlip", arguments => selecting.Value.SwitchFlip(arguments));
        yield return Core(RoomCommandIds.SelectPrevious, "Rooms.SelectPrevious", () => selecting.Value.SelectPrevious());
    }
}
