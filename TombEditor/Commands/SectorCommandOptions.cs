#nullable enable

namespace TombEditor.Commands;

/// <summary>The floor or the ceiling of a sector.</summary>
public enum SectorLayer
{
    /// <summary>The floor.</summary>
    Floor,

    /// <summary>The ceiling.</summary>
    Ceiling
}

/// <summary>The direction of a vertical change.</summary>
public enum VerticalDirection
{
    /// <summary>Up.</summary>
    Up,

    /// <summary>Down.</summary>
    Down
}

/// <summary>What a sector is set to.</summary>
public enum SectorKind
{
    /// <summary>A floor sector; its floor has no diagonal step, and a diagonal wall is gone from its ceiling too.</summary>
    Floor,

    /// <summary>A floor sector; its ceiling has no diagonal step, and a diagonal wall is gone from its floor too.</summary>
    Ceiling,

    /// <summary>A wall.</summary>
    Wall
}

/// <summary>The diagonal step that a command sets or rotates.</summary>
public enum DiagonalTarget
{
    /// <summary>The diagonal step of the floor.</summary>
    FloorStep,

    /// <summary>The diagonal step of the ceiling.</summary>
    CeilingStep,

    /// <summary>The diagonal wall.</summary>
    Wall
}

/// <summary>A flag of a sector that a command toggles.</summary>
public enum SectorFlag
{
    /// <summary>The box flag.</summary>
    Box,

    /// <summary>The death flag.</summary>
    Death,

    /// <summary>The monkeyswing flag.</summary>
    Monkeyswing,

    /// <summary>Climbing on the north side (positive Z) of the sector.</summary>
    ClimbNorth,

    /// <summary>Climbing on the east side (positive X) of the sector.</summary>
    ClimbEast,

    /// <summary>Climbing on the south side (negative Z) of the sector.</summary>
    ClimbSouth,

    /// <summary>Climbing on the west side (negative X) of the sector.</summary>
    ClimbWest,

    /// <summary>The floor cannot be walked on.</summary>
    NotWalkable,

    /// <summary>The beetle checkpoint, or the minecart right (TR3 and later).</summary>
    Beetle,

    /// <summary>The trigger triggerer, or the minecart left (TR3 and later).</summary>
    TriggerTriggerer
}
