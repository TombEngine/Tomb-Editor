#nullable enable

namespace TombEditor.Commands;

/// <summary>A flag or a state of a room that a command sets or toggles.</summary>
public enum RoomFlag
{
    /// <summary>The room is outside: wind blows in it, and rain and snow fall. TR1 does not know it.</summary>
    Outside,

    /// <summary>The room shows the sky. TR1 does not know it.</summary>
    Skybox,

    /// <summary>The global lens flare is off in the room (TR4, TR5, TRNG and Tomb Engine).</summary>
    NoLensflare,

    /// <summary>The room is left out of the pathfinding of the game.</summary>
    NoPathfinding,

    /// <summary>The room is cold (TRNG, TRX and Tomb Engine).</summary>
    Cold,

    /// <summary>The room has no caustics when it is a water room (Tomb Engine).</summary>
    NoCaustics,

    /// <summary>The room hurts (TRNG, TRX and Tomb Engine).</summary>
    Damage,

    /// <summary>The position of the room is locked, so that it does not move.</summary>
    Locked,

    /// <summary>The room is hidden in the editor.</summary>
    Hidden
}

/// <summary>The kind of the rooms that a command selects.</summary>
public enum RoomSelectionKind
{
    /// <summary>The rooms that show the sky.</summary>
    Sky,

    /// <summary>The water rooms.</summary>
    Water,

    /// <summary>The rooms that are outside.</summary>
    Outside,

    /// <summary>The quicksand rooms.</summary>
    Quicksand
}
