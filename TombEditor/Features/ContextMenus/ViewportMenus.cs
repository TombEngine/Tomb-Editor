#nullable enable

namespace TombEditor.Features.ContextMenus;

/// <summary>The menus that the right button opens in the 3D view.</summary>
/// <param name="ofObject">The menu of an object.</param>
/// <param name="ofSelection">The menu of the selected sectors.</param>
/// <param name="ofSector">The menu of a sector that is not selected.</param>
internal sealed class ViewportMenus(MaterialObjectWpfContextMenu ofObject, SelectedGeometryWpfContextMenu ofSelection, SectorWpfContextMenu ofSector)
{
    /// <summary>Gets the menu of an object.</summary>
    public MaterialObjectWpfContextMenu OfObject => ofObject;

    /// <summary>Gets the menu of the selected sectors.</summary>
    public SelectedGeometryWpfContextMenu OfSelection => ofSelection;

    /// <summary>Gets the menu of a sector that is not selected.</summary>
    public SectorWpfContextMenu OfSector => ofSector;
}
