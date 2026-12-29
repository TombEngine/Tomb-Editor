#nullable enable

using System.Windows;
using System.Windows.Controls;
using TombEditor.Extensions;

namespace TombEditor.Features.ContextMenus;

/// <summary>The menus that the right button opens in the 3D view.</summary>
/// <param name="ofObject">The menu of an object.</param>
/// <param name="ofSelection">The menu of the selected sectors.</param>
/// <param name="ofSector">The menu of a sector that is not selected.</param>
/// <param name="extensions">Adds the commands of the extensions, or <see langword="null"/> without them.</param>
internal sealed class ViewportMenus(
    MaterialObjectWpfContextMenu ofObject, SelectedGeometryWpfContextMenu ofSelection, SectorWpfContextMenu ofSector, ExtensionMenuItems? extensions = null)
{
    /// <summary>Gets the menu of an object.</summary>
    public MaterialObjectWpfContextMenu OfObject => ofObject;

    /// <summary>Gets the menu of the selected sectors.</summary>
    public SelectedGeometryWpfContextMenu OfSelection => ofSelection;

    /// <summary>Gets the menu of a sector that is not selected.</summary>
    public SectorWpfContextMenu OfSector => ofSector;

    /// <summary>Shows the menu of the free space, which has nothing but commands of extensions.</summary>
    /// <param name="target">The view that was clicked.</param>
    /// <returns>The menu, or <see langword="null"/> when there is no such command.</returns>
    public ContextMenu? ShowOfSpace(UIElement target)
        => extensions?.Show(LevelMenus.View, target);
}
