#nullable enable

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The bodies of the interactive commands of the Navigation group (<see cref="NavigationCommandContributor"/>) that are more than one call. Every caller of an interactive id (the menu, the keys, the
/// host) runs the body of its entry, so every path runs the same code.
/// </summary>
internal static class NavigationInteractiveCommands
{
    /// <summary>Widens every selected half of a sector to the whole sector; the shape and the arrow of the selection stay.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void WidenHalfSelection(CommandArgs args)
    {
        SectorSelection selection = args.Editor.SelectedSectors;

        if (selection.Valid && selection.Region.HasHalves)
            args.Editor.SelectedSectors = new SectorSelection { Region = selection.Region.Widened(), Arrow = selection.Arrow };
    }
}
