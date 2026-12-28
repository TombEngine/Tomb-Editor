using System.Numerics;

namespace TombEditor.Extensions;

/// <summary>
/// What is under the mouse in the 3D view.
/// </summary>
public sealed record ToolPoint
{
    /// <summary>Gets the room.</summary>
    public required RoomId Room { get; init; }

    /// <summary>Gets the place on the surface under the mouse in the level, in units.</summary>
    public required Vector3 Position { get; init; }

    /// <summary>Gets the same place in the room, in units from <see cref="LevelRoom.Position"/>.</summary>
    public required Vector3 PositionInRoom { get; init; }

    /// <summary>Gets the sector along X. The outer wall is sector 0. An object can stick out of its room, so for one it can also be outside.</summary>
    public required int SectorX { get; init; }

    /// <summary>Gets the sector along Z.</summary>
    public required int SectorZ { get; init; }

    /// <summary>Gets the sectors under the <see cref="SectorPatch"/> of the tool that lie in the room, or <see langword="null"/> for a tool without one.</summary>
    public SectorArea? Area { get; init; }

    /// <summary>Gets what part of the sector is under the mouse, or <see langword="null"/> when an object is.</summary>
    public ToolSurface? Surface { get; init; }

    /// <summary>Gets the object under the mouse, or <see langword="null"/> when a sector is.</summary>
    public ObjectId? Object { get; init; }
}

/// <summary>
/// The parts of a sector that the mouse can point at.
/// </summary>
public enum ToolSurface
{
    /// <summary>The floor.</summary>
    Floor,

    /// <summary>The ceiling.</summary>
    Ceiling,

    /// <summary>A wall, also the step between two floors or ceilings.</summary>
    Wall
}
