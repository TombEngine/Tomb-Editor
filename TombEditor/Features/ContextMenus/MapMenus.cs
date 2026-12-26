#nullable enable

namespace TombEditor.Features.ContextMenus;

/// <summary>The menus that the right button opens in the 2D map.</summary>
/// <param name="ofSelection">The menu of the selected rooms.</param>
/// <param name="ofSpace">The menu of the free space and of rooms that are not selected.</param>
internal sealed class MapMenus(SelectedRoomWpfContextMenu ofSelection, Space2DMapWpfContextMenu ofSpace)
{
    /// <summary>Gets the menu of the selected rooms.</summary>
    public SelectedRoomWpfContextMenu OfSelection => ofSelection;

    /// <summary>Gets the menu of the free space and of rooms that are not selected.</summary>
    public Space2DMapWpfContextMenu OfSpace => ofSpace;
}
