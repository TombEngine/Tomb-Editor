#nullable enable

using System;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.SectorEditing;

/// <summary>
/// The face that a tool for heights takes hold of when it is pressed. A face between the floor and the ceiling stands for the nearer of the two, and the wall of a diagonal step for the half that it
/// belongs to.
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
        Face = face;
        MoveToSurface(height);
    }

    /// <summary>Gets the face that stands for the pressed one.</summary>
    public SectorFace Face { get; private set; }

    /// <summary>Gets whether the face belongs to the floor instead of the ceiling.</summary>
    public bool BelongsToFloor => Face.IsFloor() || Face.IsFloorWall();

    private Sector Sector => _room.GetSectorTry(_position.X, _position.Y);

    private bool IsOnDiagonalStep => BelongsToFloor ? Sector.Floor.DiagonalSplit != DiagonalSplit.None : Sector.Ceiling.DiagonalSplit != DiagonalSplit.None;

    /// <summary>
    /// Gets whether the face belongs to the step half of a diagonal step: it is the step, or a wall on one of its two sides. The answer follows the split that the sector has now, because a drag can swap the
    /// halves.
    /// </summary>
    public bool IsOnStepHalf
    {
        get
        {
            if (IsOnDiagonalStep)
            {
                if (BelongsToFloor)
                {
                    switch (Sector.Floor.DiagonalSplit)
                    {
                        case DiagonalSplit.XnZp:
                            if ((Face is SectorFace.Floor_Triangle2 or
                                SectorFace.Wall_NegativeZ_QA or
                                SectorFace.Wall_PositiveX_QA) ||
                                Face.IsSpecificFloorSplit(Direction.NegativeZ) ||
                                Face.IsSpecificFloorSplit(Direction.PositiveX))
                                return true;
                            break;
                        case DiagonalSplit.XpZn:
                            if ((Face is SectorFace.Floor or
                                SectorFace.Wall_NegativeX_QA or
                                SectorFace.Wall_PositiveZ_QA) ||
                                Face.IsSpecificFloorSplit(Direction.NegativeX) ||
                                Face.IsSpecificFloorSplit(Direction.PositiveZ))
                                return true;
                            break;
                        case DiagonalSplit.XpZp:
                            if ((Face is SectorFace.Floor_Triangle2 or
                                SectorFace.Wall_NegativeX_QA or
                                SectorFace.Wall_NegativeZ_QA) ||
                                Face.IsSpecificFloorSplit(Direction.NegativeX) ||
                                Face.IsSpecificFloorSplit(Direction.NegativeZ))
                                return true;
                            break;
                        case DiagonalSplit.XnZn:
                            if ((Face is SectorFace.Floor or
                                SectorFace.Wall_PositiveX_QA or
                                SectorFace.Wall_PositiveZ_QA) ||
                                Face.IsSpecificFloorSplit(Direction.PositiveX) ||
                                Face.IsSpecificFloorSplit(Direction.PositiveZ))
                                return true;
                            break;
                    }
                }
                else
                {
                    switch (Sector.Ceiling.DiagonalSplit)
                    {
                        case DiagonalSplit.XnZp:
                            if ((Face is SectorFace.Ceiling_Triangle2 or
                                SectorFace.Wall_NegativeZ_WS or
                                SectorFace.Wall_PositiveX_WS) ||
                                Face.IsSpecificCeilingSplit(Direction.NegativeZ) ||
                                Face.IsSpecificCeilingSplit(Direction.PositiveX))
                                return true;
                            break;
                        case DiagonalSplit.XpZn:
                            if ((Face is SectorFace.Ceiling or
                                SectorFace.Wall_NegativeX_WS or
                                SectorFace.Wall_PositiveZ_WS) ||
                                Face.IsSpecificCeilingSplit(Direction.NegativeX) ||
                                Face.IsSpecificCeilingSplit(Direction.PositiveZ))
                                return true;
                            break;
                        case DiagonalSplit.XpZp:
                            if ((Face is SectorFace.Ceiling_Triangle2 or
                                SectorFace.Wall_NegativeX_WS or
                                SectorFace.Wall_NegativeZ_WS) ||
                                Face.IsSpecificCeilingSplit(Direction.NegativeX) ||
                                Face.IsSpecificCeilingSplit(Direction.NegativeZ))
                                return true;
                            break;
                        case DiagonalSplit.XnZn:
                            if ((Face is SectorFace.Ceiling or
                                SectorFace.Wall_PositiveX_WS or
                                SectorFace.Wall_PositiveZ_WS) ||
                                Face.IsSpecificCeilingSplit(Direction.PositiveX) ||
                                Face.IsSpecificCeilingSplit(Direction.PositiveZ))
                                return true;
                            break;
                    }
                }
            }
            return false;
        }
    }

    private void MoveToSurface(float height)
    {
        // We need to relocate picked diagonal faces, because behavior is undefined
        // for these cases if diagonal step was raised above limit and swapped.
        // Also, we relocate middle face pickings for walls to nearest floor or ceiling face.

        if (Face.IsReverseDiagonal())
        {
            // The reverse face of a step whose halves cross is the side of the step half.
            bool isFloor = Face == SectorFace.Wall_Diagonal_QA_Reverse;
            DiagonalSplit split = isFloor ? Sector.Floor.DiagonalSplit : Sector.Ceiling.DiagonalSplit;
            SectorFace first = isFloor ? SectorFace.Floor : SectorFace.Ceiling;
            SectorFace second = isFloor ? SectorFace.Floor_Triangle2 : SectorFace.Ceiling_Triangle2;

            if (split != DiagonalSplit.None)
                Face = split.GetHalfOf(first) == SurfaceHalf.Step ? first : second;
        }
        else if (Face is SectorFace.Wall_Diagonal_QA || Face.IsSpecificFloorSplit(Direction.Diagonal))
        {
            switch (Sector.Floor.DiagonalSplit)
            {
                case DiagonalSplit.XnZp:
                case DiagonalSplit.XpZp:
                    Face = SectorFace.Floor;
                    break;
                case DiagonalSplit.XpZn:
                case DiagonalSplit.XnZn:
                    Face = SectorFace.Floor_Triangle2;
                    break;
            }
        }
        else if (Face is SectorFace.Wall_Diagonal_WS || Face.IsSpecificCeilingSplit(Direction.Diagonal))
        {
            switch (Sector.Ceiling.DiagonalSplit)
            {
                case DiagonalSplit.XnZp:
                case DiagonalSplit.XpZp:
                    Face = SectorFace.Ceiling;
                    break;
                case DiagonalSplit.XpZn:
                case DiagonalSplit.XnZn:
                    Face = SectorFace.Ceiling_Triangle2;
                    break;
            }
        }
        else if (Face is
            SectorFace.Wall_NegativeX_Middle or
            SectorFace.Wall_NegativeZ_Middle or
            SectorFace.Wall_PositiveX_Middle or
            SectorFace.Wall_PositiveZ_Middle or
            SectorFace.Wall_Diagonal_Middle)
        {
            if (!_room.IsFaceDefined(_position.X, _position.Y, Face))
                throw new InvalidOperationException("The room does not draw " + Face + " of the sector " + _position + ".");

            float highest = _room.GetFaceHighestPoint(_position.X, _position.Y, Face);
            float lowest = _room.GetFaceLowestPoint(_position.X, _position.Y, Face);

            if (highest - height > height - lowest)
                switch (Sector.Floor.DiagonalSplit)
                {
                    default:
                    case DiagonalSplit.XnZp:
                    case DiagonalSplit.XpZp:
                        Face = SectorFace.Floor;
                        break;
                    case DiagonalSplit.XpZn:
                    case DiagonalSplit.XnZn:
                        Face = SectorFace.Floor_Triangle2;
                        break;
                }
            else
                switch (Sector.Ceiling.DiagonalSplit)
                {
                    default:
                    case DiagonalSplit.XnZp:
                    case DiagonalSplit.XpZp:
                        Face = SectorFace.Ceiling;
                        break;
                    case DiagonalSplit.XpZn:
                    case DiagonalSplit.XnZn:
                        Face = SectorFace.Ceiling_Triangle2;
                        break;
                }
        }
    }
}
