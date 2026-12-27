using System;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.SectorEditing;

/// <summary>
/// The face that a tool for heights takes hold of when it is pressed. The middle of a wall stands for the nearer one of the floor and the ceiling, and the wall along the diagonal of a
/// step for the half whose side it is.
/// </summary>
public sealed class GrabbedFace
{
    private readonly Room _room;
    private readonly VectorInt2 _position;

    /// <summary>Takes hold of a face.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The sector in the room.</param>
    /// <param name="face">The pressed face, which the room draws.</param>
    /// <param name="height">The height of the pressed point, in the coordinates of the room.</param>
    /// <exception cref="InvalidOperationException">The face is the middle of a wall that the room does not draw.</exception>
    public GrabbedFace(Room room, VectorInt2 position, SectorFace face, float height)
    {
        _room = room;
        _position = position;

        if (face.IsMiddleWall())
            Face = GetNearerSurface(face, height);
        else
            Face = face.IsDiagonal() ? GetHalfAtDiagonal(face) : face;
    }

    /// <summary>Gets the face that stands for the pressed one.</summary>
    public SectorFace Face { get; }

    /// <summary>Gets whether the face belongs to the floor instead of the ceiling.</summary>
    public bool BelongsToFloor => Face.IsOnFloor();

    /// <summary>
    /// Gets whether the face belongs to the step half of a diagonal step. The answer follows the split that the sector has now, because a drag can swap the halves.
    /// </summary>
    public bool IsOnStepHalf => SectorHalf.IsOnStepHalf(Sector, Face);

    private Sector Sector => _room.GetSectorTry(_position.X, _position.Y);

    private SectorFace GetNearerSurface(SectorFace face, float height)
    {
        if (!_room.IsFaceDefined(_position.X, _position.Y, face))
            throw new InvalidOperationException($"The room does not draw {face} of the sector {_position}.");

        float toCeiling = _room.GetFaceHighestPoint(_position.X, _position.Y, face) - height;
        float toFloor = height - _room.GetFaceLowestPoint(_position.X, _position.Y, face);
        bool isFloor = toFloor < toCeiling;

        return GetSurface(isFloor).FaceOf(SurfaceHalf.Main, isFloor);
    }

    // The wall along the diagonal can vanish or turn round while its step is dragged, so the tool holds the half whose side it is. Where the halves cross, the reverse wall is
    // the side of the step half.
    private SectorFace GetHalfAtDiagonal(SectorFace wall)
    {
        bool isFloor = wall.IsOnFloor();
        SectorSurface surface = GetSurface(isFloor);

        if (surface.DiagonalSplit == DiagonalSplit.None)
            return wall;

        return surface.FaceOf(wall.IsReverseDiagonal() ? SurfaceHalf.Step : SurfaceHalf.Main, isFloor);
    }

    private SectorSurface GetSurface(bool isFloor)
        => isFloor ? Sector.Floor : Sector.Ceiling;
}
