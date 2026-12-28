#nullable enable

using System.Linq;
using TombEditor.Modes;
using TombEditor.Navigation;
using TombEditor.Notifications;
using TombEditor.Objects;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The bodies of the interactive commands that select, bookmark, find and stamp objects, and of Select all. Their entries in the command table are in <see cref="ObjectInteractiveCommands"/> and
/// <see cref="EditInteractiveCommands"/>.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="modes">The mode, the tool and the action of the editor.</param>
/// <param name="picks">What the user picked: the texture, the items, the bookmark and the color.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="navigation">Selects rooms for the user.</param>
/// <param name="search">Finds and shows objects.</param>
/// <param name="clicks">Tells which item is chosen in the item browser.</param>
internal sealed class ObjectSelectionCommands(
    LevelSession session,
    ISelectionService selection,
    IModeService modes,
    IPickService picks,
    INotificationService notifications,
    RoomNavigation navigation,
    ObjectSearch search,
    ObjectClickPlacement clicks)
{
    /// <summary>Selects the sector of the lowest floor below the selected object.</summary>
    public void SelectFloorBelowSelected()
        => SelectFloorBelow(selection.Object);

    /// <summary>Selects the sector of the lowest floor below an object, in the room that it belongs to.</summary>
    /// <param name="instance">The object; one without a position is refused with a message.</param>
    public void SelectFloorBelow(ObjectInstance? instance)
    {
        if (instance is not PositionBasedObjectInstance positioned)
        {
            notifications.NotifyOrClear("Please select an object.", PopupType.Error);
            return;
        }

        Room? room = positioned.Room.ProbeLowestSector(positioned.SectorPosition, true, out VectorInt2 sector).Room;

        if (room is null)
        {
            notifications.NotifyOrClear("Current object position is out of room bounds.", PopupType.Error);
            return;
        }

        if (room != selection.Room)
            selection.SelectRooms([room]);

        selection.SelectSectors(new SectorSelection { Start = sector, End = sector });
    }

    /// <summary>Starts the placement mode for copies of the selected object.</summary>
    public void StampSelected()
        => Stamp(selection.Object);

    /// <summary>Starts the placement mode for copies of an object.</summary>
    /// <param name="instance">The object; one without a place of its own, such as a trigger, is refused with a message. It is selected and bookmarked when nothing is selected.</param>
    public void Stamp(ObjectInstance? instance)
    {
        if (instance is not ISpatial)
        {
            notifications.NotifyOrClear("No object selected. \nYou have to select position-based object before you can copy it.", PopupType.Info);
            return;
        }

        if ((instance is VolumeInstance || (instance is ObjectGroup group && group.Any(static member => member is VolumeInstance))) && !session.Level.Settings.Engine.Objects.HasVolumes)
        {
            notifications.NotifyOrClear("Volume is not supported in current game version.", PopupType.Info);
            return;
        }

        if (selection.Object is null)
        {
            selection.SelectObject(instance);
            Bookmark(instance);
        }

        modes.SetAction(new EditorActionPlace(true, (_, _) => instance.Clone()));
    }

    /// <summary>Remembers the selected object, or forgets the one that is remembered when none is selected.</summary>
    public void BookmarkSelected()
        => Bookmark(selection.Object);

    /// <summary>Remembers an object, which the user can then select again and use for triggers.</summary>
    /// <param name="instance">The object, or <see langword="null"/> to forget the one that is remembered.</param>
    public void Bookmark(ObjectInstance? instance)
    {
        picks.SetBookmark(instance);
        notifications.NotifyOrClear("Object bookmarked: " + picks.Bookmark, PopupType.Info);
    }

    /// <summary>Selects the bookmarked object.</summary>
    public void SelectBookmarked()
        => selection.SelectObject(picks.Bookmark);

    /// <summary>Adds an object to the selected ones, or takes it out when it is one of them. Only objects with a position are selected together; any other object, or a group, changes nothing.</summary>
    /// <param name="instance">The object.</param>
    public void ToggleSelection(ObjectInstance instance)
    {
        if (instance is PositionBasedObjectInstance toggled and not ObjectGroup)
            selection.SelectObject(ObjectGroups.Toggle(selection.Object, toggled));
    }

    /// <summary>Selects the objects on the selected sectors together with what is selected already. No sector is selected afterwards.</summary>
    public void SelectInSelectedArea()
        => SelectInArea(selection.Sectors);

    /// <summary>Selects the objects on sectors of the selected room together with what is selected already.</summary>
    /// <param name="area">The sectors.</param>
    /// <param name="clearsSectors">Whether no sector is selected afterwards.</param>
    public void SelectInArea(SectorSelection area, bool clearsSectors = true)
    {
        if (selection.Room is not { } room || !area.Valid)
        {
            notifications.NotifyOrClear("Please define a valid group of sectors.", PopupType.Error);
            return;
        }

        ObjectInstance? selected = selection.Object;
        bool hasFound = false;

        foreach (PositionBasedObjectInstance instance in room.Objects)
        {
            if (instance == selected || !area.Region.Contains(instance.SectorPosition))
                continue;

            ToggleSelection(instance);
            hasFound = true;
        }

        if (!hasFound && selected is null)
        {
            notifications.NotifyOrClear("Defined area has no objects. None were selected.", PopupType.Info);
            return;
        }

        if (clearsSectors)
            selection.SelectSectors(SectorSelection.None);
    }

    /// <summary>Shows the next object of the item that is chosen in the browsers.</summary>
    public void LocateItem()
        => CommandRefusedException.ReportOn(notifications, () =>
        {
            ItemType item = clicks.GetChosenItem();

            if (!search.ShowNext(instance => instance is ItemInstance found && found.ItemType == item))
                notifications.NotifyOrClear("No object of the selected item type found.", PopupType.Info);
        });

    /// <summary>Shows the next object that shows an imported geometry.</summary>
    /// <param name="geometry">The geometry, or <see langword="null"/> for none, which shows nothing.</param>
    public void LocateImportedGeometry(ImportedGeometry? geometry)
    {
        if (geometry is null)
            return;

        if (!search.ShowNext(instance => instance is ImportedGeometryInstance found && found.Model?.UniqueID == geometry.UniqueID))
            notifications.NotifyOrClear("No such imported geometry found.", PopupType.Info);
    }

    /// <summary>Selects every room in the 2D map, or every sector of the selected room in the other modes.</summary>
    public void SelectAll()
    {
        if (modes.Mode == EditorMode.Map2D)
            navigation.SelectRooms(session.Level.ExistingRooms, true);
        else if (selection.Room is { } room)
            selection.SelectSectors(new SectorSelection { Region = room.LocalArea });
    }
}
