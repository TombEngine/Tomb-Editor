#nullable enable

using Nickelony.Toolkit.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombEditor.Navigation;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The cores of the Navigation commands over the editor. The camera target is computed without the renderer (<see cref="ViewFocus"/>) and handed to the 3D view as an editor event
/// (<see cref="FocusViewEvent"/>), which the view applies to its camera.
/// </summary>
/// <remarks>
/// A focus selects what it shows: the room becomes the selected room (the editor clears the sector selection when the selected room changes), an area becomes the sector selection, and an
/// object becomes the selected object. It changes no level data and makes no undo step. The editor mode stays as the user set it.
/// </remarks>
/// <param name="editor">Gives the editor whose view moves.</param>
/// <param name="objects">Resolves the address of an object.</param>
public sealed class NavigationServices(EditorAccessor editor, IObjectServices objects) : INavigationServices
{
    /// <inheritdoc />
    public FocusResult Focus(FocusArguments arguments)
    {
        Editor current = editor.Current;
        Level level = current.Level;

        if (arguments.Object is { } target)
        {
            if (arguments.Room is not null || arguments.Area is not null)
                throw new CommandInvalidArgumentsException("Give either object, or room with an optional area, not both: the object names its room.");

            ObjectInstance instance = objects.Resolve(target);
            Room objectRoom = instance.Room ?? throw new CommandInvalidArgumentsException("The object is not part of a room.");

            current.SelectRoom(objectRoom);
            current.SelectedObject = instance;

            ObjectSummary? summary = new ObjectAddressBook(level).Find(instance)?.Summary;

            return Show(current, objectRoom, ViewFocus.OfObject(instance, objectRoom), null, summary);
        }

        if (arguments.Room is not { } slot)
            throw new CommandInvalidArgumentsException("Give room (with an optional area) or object.");

        Room room = RoomLookup.Get(level, slot);

        current.SelectRoom(room);

        if (arguments.Area is not { } rectangle)
            return Show(current, room, ViewFocus.OfRoom(room), null, null);

        RectangleInt2 area = rectangle.ToArea(slot, room);

        current.SelectedSectors = new SectorSelection { Region = area };

        return Show(current, room, ViewFocus.OfArea(room, area), SectorRect.From(area), null);
    }

    private static FocusResult Show(Editor current, Room room, ViewFocus focus, SectorRect? area, ObjectSummary? selected)
    {
        current.RaiseEvent(new FocusViewEvent(focus));

        return new FocusResult(
            RoomLookup.GetSlot(current.Level, room),
            room.Name,
            area,
            selected,
            new WorldPoint(focus.Target.X, focus.Target.Y, focus.Target.Z),
            focus.Distance,
            current.Mode is not EditorMode.Map2D);
    }
}
