#nullable enable

using TombEditor.Modes;
using TombEditor.Navigation;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.WPF;

namespace TombEditor.Features.DockableViews.SectorOptionsPanel;

/// <summary>
/// What the user does in the 2D grid of the sectors: selects sectors and the portals and triggers on them, goes through a portal, opens a trigger and places the camera.
/// </summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="modes">The mode, the tool and the action of the editor.</param>
/// <param name="camera">The requests to the 3D view.</param>
/// <param name="navigation">Goes to the rooms of the open level.</param>
/// <param name="actions">Opens the window of a trigger.</param>
internal sealed class SectorGridActions(
    ICurrent<ISelectionService> selection,
    IModeService modes,
    ICameraRequests camera,
    ICurrent<RoomNavigation> navigation,
    IPanelActions actions)
{
    /// <summary>Gets whether the next click on a sector places the camera there.</summary>
    public bool IsRelocatingCamera => modes.Action is EditorActionRelocateCamera;

    /// <summary>Gets the selected room.</summary>
    public Room? SelectedRoom => selection.Value.Room;

    /// <summary>Gets the selected sectors.</summary>
    public SectorSelection Sectors => selection.Value.Sectors;

    /// <summary>Gets the selected object.</summary>
    public ObjectInstance? SelectedObject => selection.Value.Object;

    /// <summary>Selects sectors.</summary>
    /// <param name="sectors">The sectors.</param>
    public void SelectSectors(SectorSelection sectors)
        => selection.Value.SelectSectors(sectors);

    /// <summary>Selects an object.</summary>
    /// <param name="instance">The object, or <see langword="null"/> for none.</param>
    public void SelectObject(ObjectInstance? instance)
        => selection.Value.SelectObject(instance);

    /// <summary>Places the camera above a sector of the selected room.</summary>
    /// <param name="sector">The sector.</param>
    public void MoveCamera(VectorInt2 sector)
        => camera.MoveCameraToSector(sector);

    /// <summary>Goes through a portal to the room behind it, or opens the window of a trigger.</summary>
    /// <param name="room">The room that the grid shows.</param>
    /// <param name="instance">The selected portal or trigger, which was clicked again.</param>
    public void Open(Room room, SectorBasedObjectInstance instance)
    {
        if (instance is PortalInstance portal)
        {
            if (room.AlternateBaseRoom is not null && portal.AdjoiningRoom.Alternated)
            {
                navigation.Value.SelectRoom(portal.AdjoiningRoom.AlternateRoom);
                SelectObject(portal.FindOppositePortal(room).FindAlternatePortal(portal.AdjoiningRoom.AlternateRoom));
            }
            else
            {
                navigation.Value.SelectRoom(portal.AdjoiningRoom);
                SelectObject(portal.FindOppositePortal(room));
            }
        }
        else if (instance is TriggerInstance)
        {
            actions.EditObject(instance, WPFUtils.GetWindowOwner());
        }
    }
}
