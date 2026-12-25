#nullable enable

using TombEditor.Commands.Objects;
using TombEditor.Notifications;

namespace TombEditor.Commands;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Sectors"/>, which the Sectors group claims (<see cref="SectorsCommandContributor"/>): their entries in the command table
/// (<see cref="AddTo"/>), and their bodies. Each body reads the selection of the editor, calls the core (<see cref="ISectorServices"/>), and shows a refusal of the core as the toast that the old
/// command showed (<see cref="CommandRefusedException.ReportOn(INotificationService, System.Action)"/>). Every caller of an interactive id runs the body of its entry, so every path runs the same code.
/// </summary>
/// <param name="arguments">Runs a core on the selected sectors.</param>
/// <param name="ghostBlocks">The diagonals of ghost blocks, which the diagonal commands change when one is the last selection.</param>
internal sealed class SectorInteractiveCommands(SectorSelectionArguments arguments, GhostBlockDiagonalCommands ghostBlocks)
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Sectors"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="commands">The command table.</param>
    public static void AddTo(InteractiveCommandTable commands)
    {
        InteractiveCommandTable<SectorInteractiveCommands> table = commands.For<SectorInteractiveCommands>();

        table.Add("SetFloor", "Set floor", CommandType.Sectors, static (sectors, _) => sectors.SetPlain(SectorKind.Floor));
        table.Add("SetCeiling", "Set ceiling", CommandType.Sectors, static (sectors, _) => sectors.SetPlain(SectorKind.Ceiling));
        table.Add("SetWall", "Set wall", CommandType.Sectors, static (sectors, _) => sectors.SetKind(SectorKind.Wall));
        table.Add("SetBox", "Set box sector property", CommandType.Sectors, static (sectors, _) => sectors.SetFlag(SectorFlag.Box));
        table.Add("SetDeath", "Set death sector property", CommandType.Sectors, static (sectors, _) => sectors.SetFlag(SectorFlag.Death));
        table.Add("SetMonkeyswing", "Set monkeyswing sector property", CommandType.Sectors, static (sectors, _) => sectors.SetFlag(SectorFlag.Monkeyswing));
        table.Add("SetClimbPositiveZ", "Climb on North sector side", CommandType.Sectors, static (sectors, _) => sectors.SetFlag(SectorFlag.ClimbNorth));
        table.Add("SetClimbPositiveX", "Climb on East sector side", CommandType.Sectors, static (sectors, _) => sectors.SetFlag(SectorFlag.ClimbEast));
        table.Add("SetClimbNegativeZ", "Climb on South sector side", CommandType.Sectors, static (sectors, _) => sectors.SetFlag(SectorFlag.ClimbSouth));
        table.Add("SetClimbNegativeX", "Climb on West sector side", CommandType.Sectors, static (sectors, _) => sectors.SetFlag(SectorFlag.ClimbWest));
        table.Add("SetNotWalkable", "Set non-walkable floor", CommandType.Sectors, static (sectors, _) => sectors.SetFlag(SectorFlag.NotWalkable));
        table.Add("SetDiagonalFloorStep", "Set or rotate diagonal floor step", CommandType.Sectors, static (sectors, _) => sectors.SetDiagonal(DiagonalTarget.FloorStep));
        table.Add("SetDiagonalCeilingStep", "Set or rotate diagonal ceiling step", CommandType.Sectors, static (sectors, _) => sectors.SetDiagonal(DiagonalTarget.CeilingStep));
        table.Add("SetDiagonalWall", "Set or rotate diagonal wall", CommandType.Sectors, static (sectors, _) => sectors.SetDiagonal(DiagonalTarget.Wall));
        table.Add("SetBeetleCheckpoint", "Set beetle checkpoint / minecart right (TR3/TRX)", CommandType.Sectors, static (sectors, _) => sectors.SetFlag(SectorFlag.Beetle));
        table.Add("SetTriggerTriggerer", "Set trigger triggerer / minecart left (TR3/TRX)", CommandType.Sectors, static (sectors, _) => sectors.SetFlag(SectorFlag.TriggerTriggerer));
        table.Add("ToggleForceFloorSolid", "Force solid floor", CommandType.Sectors, static (sectors, _) => sectors.ToggleForceFloorSolid());
    }

    /// <summary>Sets the selected sectors to a floor, a ceiling or a wall.</summary>
    /// <param name="kind">What they are set to.</param>
    public void SetKind(SectorKind kind)
        => arguments.Run((services, selected) => services.SetKind(new SetSectorKindArguments(selected.Room, selected.Area, kind, selected.Cells)));

    /// <summary>Makes the selected sectors plain floors or ceilings, or takes the diagonal there off the selected ghost blocks when they are the last selection.</summary>
    /// <param name="kind">The floor or the ceiling.</param>
    public void SetPlain(SectorKind kind)
    {
        if (ghostBlocks.IsTarget())
            ghostBlocks.MakePlain(floor: kind == SectorKind.Floor);
        else
            SetKind(kind);
    }

    /// <summary>Toggles a flag of the selected sectors.</summary>
    /// <param name="flag">The flag.</param>
    public void SetFlag(SectorFlag flag)
        => arguments.Run((services, selected) => services.SetFlag(new SetSectorFlagArguments(selected.Room, selected.Area, flag, selected.Cells)));

    /// <summary>Sets or rotates a diagonal step or wall of the selected sectors, or of the selected ghost blocks when they are the last selection.</summary>
    /// <param name="target">The diagonal step.</param>
    public void SetDiagonal(DiagonalTarget target)
    {
        if (ghostBlocks.IsTarget())
            ghostBlocks.Set(target);
        else
            arguments.Run((services, selected) => services.SetDiagonal(new SetDiagonalArguments(selected.Room, selected.Area, target, selected.Cells)));
    }

    /// <summary>Toggles the forced solid floor of the selected sectors.</summary>
    public void ToggleForceFloorSolid()
        => arguments.Run((services, selected) => services.ToggleForceFloorSolid(new SectorAreaArguments(selected.Room, selected.Area, selected.Cells)));
}
