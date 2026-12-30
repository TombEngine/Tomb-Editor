using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// What is under the mouse in the 3D view, or what a search in it found (<see cref="ILevelView"/>): then its place is where the ray hit.
/// </summary>
/// <remarks>
/// A point tells what the view showed when the mouse was there. When the tool reads it later, an edit can have changed the sector since, also one of the same stroke. A texture for a face
/// that is gone by then is left out (<see cref="LevelEditOutcome.MissingFaces"/>). A tool that changes rooms during a stroke has to allow for the points from before that, <see cref="ToolStroke.Press"/>
/// among them: when a room was resized on its west or south side, their sectors, <see cref="Area"/> and <see cref="PositionInRoom"/> still count from the old corner, and when it was moved, their
/// <see cref="Position"/> is still the old place.
/// </remarks>
[Experimental(ExperimentalTypes.Tools)]
public sealed record ToolPoint
{
    /// <summary>Gets the room.</summary>
    public required RoomId Room { get; init; }

    /// <summary>Gets the place on the surface under the mouse in the level, in units.</summary>
    public required Vector3 Position { get; init; }

    /// <summary>Gets the same place in the room, in units from <see cref="LevelRoom.Position"/>.</summary>
    public required Vector3 PositionInRoom { get; init; }

    /// <summary>
    /// Gets the sector along X. The outer wall is sector 0. An object can stick out of its room, so for one it can also be outside. For an added face it is the sector that the face belongs to, also where
    /// the face reaches out of it.
    /// </summary>
    public required int SectorX { get; init; }

    /// <summary>Gets the sector along Z.</summary>
    public required int SectorZ { get; init; }

    /// <summary>Gets the sectors under the <see cref="SectorPatch"/> of the tool that lie in the room, those of its outer wall among them, or <see langword="null"/> for a tool without one.</summary>
    public SectorArea? Area { get; init; }

    /// <summary>
    /// Gets the face of the sector under the mouse, or <see langword="null"/> when an object is there. It has the name that <see cref="IOpenLevel.ReadSectorsAsync"/> gives it and that
    /// <see cref="ChangeSector.Textures"/> takes, so a floor of two halves gives the half. Under a <see cref="FloorBrush"/> it is always the whole floor (<see cref="LevelFace.Floor"/>).
    /// </summary>
    public LevelFace? Face { get; init; }

    /// <summary>
    /// Gets the place on <see cref="Face"/>, or <see langword="null"/> when an object is there. On an added face it is where that point of it belongs to, without the offsets of its corners. It is
    /// <see langword="null"/> too when a <see cref="FloorBrush"/> was laid on a floor from the side of a step, as are <see cref="Normal"/>, <see cref="Added"/> and <see cref="Texture"/>.
    /// </summary>
    public FacePlace? Place { get; init; }

    /// <summary>
    /// Gets the direction that the surface faces, with the length 1: the one of the triangle that was hit, without the smoothing of the light. It always points to the side that the ray came from, also
    /// when a face with two sides is seen from behind. It is <see langword="null"/> for moveables, lights and what the view shows as an icon.
    /// </summary>
    public Vector3? Normal { get; init; }

    /// <summary>Gets which added face is under the mouse, or <see langword="null"/> when none is. <see cref="Face"/> is the one that it belongs to.</summary>
    public AddedFaceHit? Added { get; init; }

    /// <summary>Gets the texture under the mouse, or <see langword="null"/> for an object and for a face without a texture.</summary>
    public ShownTexture? Texture { get; init; }

    /// <summary>Gets the object under the mouse, or <see langword="null"/> when a sector is.</summary>
    public ObjectId? Object { get; init; }

    /// <summary>Gets the keys that the user held. Pressing one without moving the mouse gives no new point.</summary>
    public HeldKeys HeldKeys { get; init; }

    /// <summary>Gets the line from the eye through the mouse, or the ray of a search.</summary>
    public ViewRay Ray { get; init; }
}
