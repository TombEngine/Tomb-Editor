#nullable enable

using TombEditor.Commands.Objects;

namespace TombEditor.Commands;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Sectors"/>, which the Sectors group claims (<see cref="SectorsCommandContributor"/>): their entries in the command table
/// (<see cref="AddTo"/>), and their bodies. Each body reads the selection of the editor, calls the core (<see cref="ISectorServices"/>), and shows a refusal of the core as the toast that the old
/// command showed (<see cref="CommandRefusedException.ReportOn(Editor, Action)"/>). Every caller of an interactive id runs the body of its entry, so every path runs the same code.
/// </summary>
internal static class SectorInteractiveCommands
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Sectors"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="table">The command table.</param>
    public static void AddTo(InteractiveCommandTable table)
    {
        table.Add("SetFloor", "Set floor", CommandType.Sectors, args => SetPlain(args, SectorKind.Floor));
        table.Add("SetCeiling", "Set ceiling", CommandType.Sectors, args => SetPlain(args, SectorKind.Ceiling));
        table.Add("SetWall", "Set wall", CommandType.Sectors, args => SetKind(args, SectorKind.Wall));
        table.Add("SetBox", "Set box sector property", CommandType.Sectors, args => SetFlag(args, SectorFlag.Box));
        table.Add("SetDeath", "Set death sector property", CommandType.Sectors, args => SetFlag(args, SectorFlag.Death));
        table.Add("SetMonkeyswing", "Set monkeyswing sector property", CommandType.Sectors, args => SetFlag(args, SectorFlag.Monkeyswing));
        table.Add("SetClimbPositiveZ", "Climb on North sector side", CommandType.Sectors, args => SetFlag(args, SectorFlag.ClimbNorth));
        table.Add("SetClimbPositiveX", "Climb on East sector side", CommandType.Sectors, args => SetFlag(args, SectorFlag.ClimbEast));
        table.Add("SetClimbNegativeZ", "Climb on South sector side", CommandType.Sectors, args => SetFlag(args, SectorFlag.ClimbSouth));
        table.Add("SetClimbNegativeX", "Climb on West sector side", CommandType.Sectors, args => SetFlag(args, SectorFlag.ClimbWest));
        table.Add("SetNotWalkable", "Set non-walkable floor", CommandType.Sectors, args => SetFlag(args, SectorFlag.NotWalkable));
        table.Add("SetDiagonalFloorStep", "Set or rotate diagonal floor step", CommandType.Sectors, args => SetDiagonal(args, DiagonalTarget.FloorStep));
        table.Add("SetDiagonalCeilingStep", "Set or rotate diagonal ceiling step", CommandType.Sectors, args => SetDiagonal(args, DiagonalTarget.CeilingStep));
        table.Add("SetDiagonalWall", "Set or rotate diagonal wall", CommandType.Sectors, args => SetDiagonal(args, DiagonalTarget.Wall));
        table.Add("SetBeetleCheckpoint", "Set beetle checkpoint / minecart right (TR3/TRX)", CommandType.Sectors, args => SetFlag(args, SectorFlag.Beetle));
        table.Add("SetTriggerTriggerer", "Set trigger triggerer / minecart left (TR3/TRX)", CommandType.Sectors, args => SetFlag(args, SectorFlag.TriggerTriggerer));
        table.Add("ToggleForceFloorSolid", "Force solid floor", CommandType.Sectors, ToggleForceFloorSolid);
    }

    /// <summary>Sets the selected sectors to a floor, a ceiling or a wall.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="kind">What they are set to.</param>
    public static void SetKind(CommandArgs args, SectorKind kind)
        => SectorSelectionArguments.Run(args, (services, selected) => services.SetKind(new SetSectorKindArguments(selected.Room, selected.Area, kind, selected.Cells)));

    /// <summary>Makes the selected sectors plain floors or ceilings, or takes the diagonal there off the selected ghost blocks when they are the last selection.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="kind">The floor or the ceiling.</param>
    public static void SetPlain(CommandArgs args, SectorKind kind)
    {
        if (GhostBlockDiagonalCommands.IsTarget(args.Editor))
            GhostBlockDiagonalCommands.MakePlain(args.Editor, floor: kind == SectorKind.Floor);
        else
            SetKind(args, kind);
    }

    /// <summary>Toggles a flag of the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="flag">The flag.</param>
    public static void SetFlag(CommandArgs args, SectorFlag flag)
        => SectorSelectionArguments.Run(args, (services, selected) => services.SetFlag(new SetSectorFlagArguments(selected.Room, selected.Area, flag, selected.Cells)));

    /// <summary>Sets or rotates a diagonal step or wall of the selected sectors, or of the selected ghost blocks when they are the last selection.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="target">The diagonal step.</param>
    public static void SetDiagonal(CommandArgs args, DiagonalTarget target)
    {
        if (GhostBlockDiagonalCommands.IsTarget(args.Editor))
            GhostBlockDiagonalCommands.Set(args.Editor, target);
        else
            SectorSelectionArguments.Run(args, (services, selected) => services.SetDiagonal(new SetDiagonalArguments(selected.Room, selected.Area, target, selected.Cells)));
    }

    /// <summary>Toggles the forced solid floor of the selected sectors.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void ToggleForceFloorSolid(CommandArgs args)
        => SectorSelectionArguments.Run(args, (services, selected) => services.ToggleForceFloorSolid(new SectorAreaArguments(selected.Room, selected.Area, selected.Cells)));
}
