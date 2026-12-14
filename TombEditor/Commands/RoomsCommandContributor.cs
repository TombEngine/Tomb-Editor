#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands;

/// <summary>
/// The Rooms command group: the legacy commands of the type <see cref="CommandType.Rooms"/> under their legacy ids (Interactive wrappers), and the Action cores <c>rooms.*</c> that work on rooms
/// named by their slot in <c>Level.Rooms</c> (<see cref="IRoomServices"/>).
/// </summary>
/// <remarks>
/// <para>
/// The commands that only show a dialog or a file dialog stay with <see cref="LegacyCommandContributor"/>: export and import of rooms (a file dialog, a settings dialog and a thread that writes the
/// file), the ambient light and the room properties (a color picker and a tool window). The toggle of the classic portal mirror works on the selected portal, an object whose address belongs to the Objects
/// group (a room slot and an index in the list of the room), so it stays as well.
/// </para>
/// <para>
/// The portal command (<c>AddPortal</c>) belongs to the Geometry group.
/// </para>
/// </remarks>
public sealed class RoomsCommandContributor : CommandGroupContributor
{
    private static readonly CommandGroupClaim s_claim = CommandGroupClaim.OfTypes(CommandType.Rooms)
        .Excluding("ExportRooms", "ImportRooms", "EditAmbientLight", "ApplyRoomProperties", "ToggleClassicPortalMirror");

    private readonly IRoomServices _services;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoomsCommandContributor"/> class.
    /// </summary>
    /// <param name="editor">Gives the editor that the legacy commands run on.</param>
    /// <param name="states">Tells which commands are toggles and whether they are on.</param>
    /// <param name="services">The cores of the room commands.</param>
    /// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
    /// <param name="getWindowOwner">Returns the window that owns the dialogs of a legacy command, or <see langword="null"/> for the window of the moment.</param>
    public RoomsCommandContributor(EditorAccessor editor, LegacyCommandStates states, IRoomServices services, ILocalizationService? text = null, Func<IWindowOwner?>? getWindowOwner = null)
        : base(s_claim, editor, states, text, getWindowOwner)
        => _services = services;

    /// <inheritdoc />
    public override string Contributor => "rooms";

    /// <inheritdoc />
    protected override string CategoryKey => "Rooms.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<AddRoomArguments, RoomResult>(RoomCommandIds.Add, "Rooms.Add", _services.Add);
        yield return Core<DeleteRoomsArguments, DeleteRoomsResult>(RoomCommandIds.Delete, "Rooms.Delete", _services.Delete);
        yield return Core<RoomArguments, RoomResult>(RoomCommandIds.Duplicate, "Rooms.Duplicate", _services.Duplicate);
        yield return Core<MoveRoomsArguments, RoomsResult>(RoomCommandIds.Move, "Rooms.Move", _services.Move);
        yield return Core<TransformRoomsArguments, RoomsResult>(RoomCommandIds.Transform, "Rooms.Transform", _services.Transform);
        yield return Core<MergeRoomsArguments, RoomResult>(RoomCommandIds.Merge, "Rooms.Merge", _services.Merge);
        yield return Core<SplitRoomArguments, SplitRoomResult>(RoomCommandIds.Split, "Rooms.Split", _services.Split);
        yield return Core<CropRoomArguments, RoomResult>(RoomCommandIds.Crop, "Rooms.Crop", _services.Crop);
        yield return Core<CreateAdjoiningRoomArguments, RoomResult>(RoomCommandIds.CreateAdjoining, "Rooms.CreateAdjoining", _services.CreateAdjoining);
        yield return Core<SetRoomFlagArguments, RoomFlagResult>(RoomCommandIds.SetFlag, "Rooms.SetFlag", _services.SetFlag);
        yield return Core<RenameRoomArguments, RoomResult>(RoomCommandIds.Rename, "Rooms.Rename", _services.Rename);
        yield return Core<RoomsArguments, RoomsResult>(RoomCommandIds.SelectConnected, "Rooms.SelectConnected", _services.SelectConnected);
        yield return Core<SelectRoomsWhereArguments, RoomsResult>(RoomCommandIds.SelectWhere, "Rooms.SelectWhere", _services.SelectWhere);
        yield return Core<SelectRoomsByTagsArguments, RoomsResult>(RoomCommandIds.SelectByTags, "Rooms.SelectByTags", _services.SelectByTags);
        yield return Core<RoomArguments, RoomResult>(RoomCommandIds.SwitchFlip, "Rooms.SwitchFlip", _services.SwitchFlip);
        yield return CoreWithoutArguments(RoomCommandIds.SelectPrevious, "Rooms.SelectPrevious", _services.SelectPrevious);
    }

    // A core that takes no arguments: the base class makes the descriptors of the cores that take a record.
    private CommandDescriptor CoreWithoutArguments<TResult>(string id, string textKey, Func<TResult> run)
    {
        return CommandDescriptor.Create<TResult>(
                id,
                CommandKind.Action,
                (_, _) => Task.FromResult(Invoke(run)))
            .WithTitle(Text(textKey))
            .WithCategory(Text(CategoryKey))
            .WithDescription(Text(textKey + "Description"));
    }

    private static TResult Invoke<TResult>(Func<TResult> run)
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
}
