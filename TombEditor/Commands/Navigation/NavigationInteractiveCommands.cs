#nullable enable

using TombEditor.Selection;

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The bodies of the interactive commands of the Navigation group (<see cref="NavigationCommandContributor"/>) that are more than one call. Every caller of an interactive id (the menu, the keys, the
/// host) runs the body of its entry, so every path runs the same code.
/// </summary>
/// <param name="selection">The selection of the user.</param>
internal sealed class NavigationInteractiveCommands(ISelectionService selection)
{
    /// <summary>Widens every selected half of a sector to the whole sector; the shape and the arrow of the selection stay.</summary>
    public void WidenHalfSelection()
    {
        SectorSelection sectors = selection.Sectors;

        if (sectors.Valid && sectors.Region.HasHalves)
            selection.SelectSectors(new SectorSelection { Region = sectors.Region.Widened(), Arrow = sectors.Arrow });
    }
}
