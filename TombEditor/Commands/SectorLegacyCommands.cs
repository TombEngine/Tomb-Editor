#nullable enable

namespace TombEditor.Commands;

/// <summary>
/// The bodies of the legacy commands of the Sectors group (<see cref="SectorsCommandContributor"/>): each reads the selection of the editor, calls the core (<see cref="ISectorServices"/>), and
/// shows a refusal of the core as the toast that the old command showed (<see cref="CommandRefusedException.ReportOn"/>). The entries of these commands in <see cref="CommandHandler"/> call these
/// methods, and so does every other caller of a legacy id, so every path runs the same code.
/// </summary>
internal static class SectorLegacyCommands
{
    /// <summary>Sets the selected sectors to a floor, a ceiling or a wall.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="kind">What they are set to.</param>
    public static void SetKind(CommandArgs args, SectorKind kind)
        => SectorSelectionArguments.Run(args, (services, selected) => services.SetKind(new SetSectorKindArguments(selected.Room, selected.Area, kind, selected.Cells)));

    /// <summary>Toggles a flag of the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="flag">The flag.</param>
    public static void SetFlag(CommandArgs args, SectorFlag flag)
        => SectorSelectionArguments.Run(args, (services, selected) => services.SetFlag(new SetSectorFlagArguments(selected.Room, selected.Area, flag, selected.Cells)));

    /// <summary>Sets or rotates a diagonal step of the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="target">The diagonal step.</param>
    public static void SetDiagonal(CommandArgs args, DiagonalTarget target)
        => SectorSelectionArguments.Run(args, (services, selected) => services.SetDiagonal(new SetDiagonalArguments(selected.Room, selected.Area, target, selected.Cells)));

    /// <summary>Toggles the forced solid floor of the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void ToggleForceFloorSolid(CommandArgs args)
        => SectorSelectionArguments.Run(args, (services, selected) => services.ToggleForceFloorSolid(new SectorAreaArguments(selected.Room, selected.Area, selected.Cells)));
}
