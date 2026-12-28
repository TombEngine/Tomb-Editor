#nullable enable

using System;
using System.Linq;
using TombEditor.Texturing;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Controls.Panel3D
{
    internal partial class Panel3D
    {
        /// <summary>
        /// The face that a tool for heights was pressed on. A face between the floor and the ceiling is moved to the nearer of the two.
        /// </summary>
        private class ToolHandler
        {
            public PickingResultSector ReferencePicking { get; private set; }
            public Room ReferenceRoom { get; private set; }
            public Sector ReferenceSector => ReferenceRoom.GetSectorTry(ReferencePicking.Pos.X, ReferencePicking.Pos.Y);
            public bool ReferenceIsDiagonalStep => ReferencePicking.BelongsToFloor ? ReferenceSector.Floor.DiagonalSplit != DiagonalSplit.None : ReferenceSector.Ceiling.DiagonalSplit != DiagonalSplit.None;
            public bool ReferenceIsOppositeDiagonalStep
            {
                get
                {
                    if (ReferenceIsDiagonalStep)
                    {
                        if (ReferencePicking.BelongsToFloor)
                        {
                            switch (ReferenceSector.Floor.DiagonalSplit)
                            {
                                case DiagonalSplit.XnZp:
                                    if ((ReferencePicking.Face is SectorFace.Floor_Triangle2 or
                                        SectorFace.Wall_NegativeZ_QA or
                                        SectorFace.Wall_PositiveX_QA) ||
                                        ReferencePicking.Face.IsSpecificFloorSplit(Direction.NegativeZ) ||
                                        ReferencePicking.Face.IsSpecificFloorSplit(Direction.PositiveX))
                                        return true;
                                    break;
                                case DiagonalSplit.XpZn:
                                    if ((ReferencePicking.Face is SectorFace.Floor or
                                        SectorFace.Wall_NegativeX_QA or
                                        SectorFace.Wall_PositiveZ_QA) ||
                                        ReferencePicking.Face.IsSpecificFloorSplit(Direction.NegativeX) ||
                                        ReferencePicking.Face.IsSpecificFloorSplit(Direction.PositiveZ))
                                        return true;
                                    break;
                                case DiagonalSplit.XpZp:
                                    if ((ReferencePicking.Face is SectorFace.Floor_Triangle2 or
                                        SectorFace.Wall_NegativeX_QA or
                                        SectorFace.Wall_NegativeZ_QA) ||
                                        ReferencePicking.Face.IsSpecificFloorSplit(Direction.NegativeX) ||
                                        ReferencePicking.Face.IsSpecificFloorSplit(Direction.NegativeZ))
                                        return true;
                                    break;
                                case DiagonalSplit.XnZn:
                                    if ((ReferencePicking.Face is SectorFace.Floor or
                                        SectorFace.Wall_PositiveX_QA or
                                        SectorFace.Wall_PositiveZ_QA) ||
                                        ReferencePicking.Face.IsSpecificFloorSplit(Direction.PositiveX) ||
                                        ReferencePicking.Face.IsSpecificFloorSplit(Direction.PositiveZ))
                                        return true;
                                    break;
                            }
                        }
                        else
                        {
                            switch (ReferenceSector.Ceiling.DiagonalSplit)
                            {
                                case DiagonalSplit.XnZp:
                                    if ((ReferencePicking.Face is SectorFace.Ceiling_Triangle2 or
                                        SectorFace.Wall_NegativeZ_WS or
                                        SectorFace.Wall_PositiveX_WS) ||
                                        ReferencePicking.Face.IsSpecificCeilingSplit(Direction.NegativeZ) ||
                                        ReferencePicking.Face.IsSpecificCeilingSplit(Direction.PositiveX))
                                        return true;
                                    break;
                                case DiagonalSplit.XpZn:
                                    if ((ReferencePicking.Face is SectorFace.Ceiling or
                                        SectorFace.Wall_NegativeX_WS or
                                        SectorFace.Wall_PositiveZ_WS) ||
                                        ReferencePicking.Face.IsSpecificCeilingSplit(Direction.NegativeX) ||
                                        ReferencePicking.Face.IsSpecificCeilingSplit(Direction.PositiveZ))
                                        return true;
                                    break;
                                case DiagonalSplit.XpZp:
                                    if ((ReferencePicking.Face is SectorFace.Ceiling_Triangle2 or
                                        SectorFace.Wall_NegativeX_WS or
                                        SectorFace.Wall_NegativeZ_WS) ||
                                        ReferencePicking.Face.IsSpecificCeilingSplit(Direction.NegativeX) ||
                                        ReferencePicking.Face.IsSpecificCeilingSplit(Direction.NegativeZ))
                                        return true;
                                    break;
                                case DiagonalSplit.XnZn:
                                    if ((ReferencePicking.Face is SectorFace.Ceiling or
                                        SectorFace.Wall_PositiveX_WS or
                                        SectorFace.Wall_PositiveZ_WS) ||
                                        ReferencePicking.Face.IsSpecificCeilingSplit(Direction.PositiveX) ||
                                        ReferencePicking.Face.IsSpecificCeilingSplit(Direction.PositiveZ))
                                        return true;
                                    break;
                            }
                        }
                    }
                    return false;
                }
            }

            public ToolHandler(PickingResultSector picking, Room room)
            {
                ReferencePicking = picking;
                ReferenceRoom = room;
                RelocatePicking();
            }

            private void RelocatePicking()
            {
                // We need to relocate picked diagonal faces, because behavior is undefined
                // for these cases if diagonal step was raised above limit and swapped.
                // Also, we relocate middle face pickings for walls to nearest floor or ceiling face.

                if (ReferencePicking.Face.IsReverseDiagonal())
                {
                    // The reverse face of a step whose halves cross is the side of the step half.
                    bool isFloor = ReferencePicking.Face == SectorFace.Wall_Diagonal_QA_Reverse;
                    DiagonalSplit split = isFloor ? ReferenceSector.Floor.DiagonalSplit : ReferenceSector.Ceiling.DiagonalSplit;
                    SectorFace first = isFloor ? SectorFace.Floor : SectorFace.Ceiling;
                    SectorFace second = isFloor ? SectorFace.Floor_Triangle2 : SectorFace.Ceiling_Triangle2;

                    if (split != DiagonalSplit.None)
                        ReferencePicking.Face = split.GetHalfOf(first) == SurfaceHalf.Step ? first : second;
                }
                else if (ReferencePicking.Face is SectorFace.Wall_Diagonal_QA || ReferencePicking.Face.IsSpecificFloorSplit(Direction.Diagonal))
                {
                    switch (ReferenceSector.Floor.DiagonalSplit)
                    {
                        case DiagonalSplit.XnZp:
                        case DiagonalSplit.XpZp:
                            ReferencePicking.Face = SectorFace.Floor;
                            break;
                        case DiagonalSplit.XpZn:
                        case DiagonalSplit.XnZn:
                            ReferencePicking.Face = SectorFace.Floor_Triangle2;
                            break;
                    }
                }
                else if (ReferencePicking.Face is SectorFace.Wall_Diagonal_WS || ReferencePicking.Face.IsSpecificCeilingSplit(Direction.Diagonal))
                {
                    switch (ReferenceSector.Ceiling.DiagonalSplit)
                    {
                        case DiagonalSplit.XnZp:
                        case DiagonalSplit.XpZp:
                            ReferencePicking.Face = SectorFace.Ceiling;
                            break;
                        case DiagonalSplit.XpZn:
                        case DiagonalSplit.XnZn:
                            ReferencePicking.Face = SectorFace.Ceiling_Triangle2;
                            break;
                    }
                }
                else if (ReferencePicking.Face is
                    SectorFace.Wall_NegativeX_Middle or
                    SectorFace.Wall_NegativeZ_Middle or
                    SectorFace.Wall_PositiveX_Middle or
                    SectorFace.Wall_PositiveZ_Middle or
                    SectorFace.Wall_Diagonal_Middle)
                {
                    Direction direction;
                    switch (ReferencePicking.Face)
                    {
                        case SectorFace.Wall_NegativeX_Middle:
                            direction = Direction.NegativeX;
                            break;
                        case SectorFace.Wall_PositiveX_Middle:
                            direction = Direction.PositiveX;
                            break;
                        case SectorFace.Wall_NegativeZ_Middle:
                            direction = Direction.NegativeZ;
                            break;
                        case SectorFace.Wall_PositiveZ_Middle:
                            direction = Direction.PositiveZ;
                            break;
                        default:
                            direction = Direction.Diagonal;
                            break;
                    }

                    var faces = FaceTexturing.GetFaces(ReferenceRoom, ReferencePicking.Pos, direction, SectorFaceType.Wall) ?? throw new InvalidOperationException("The picked sector is outside its room.");
                    var face = faces.First(item => item.Key == ReferencePicking.Face);

                    if (face.Value[0] - ReferencePicking.VerticalCoord > ReferencePicking.VerticalCoord - face.Value[1])
                        switch (ReferenceSector.Floor.DiagonalSplit)
                        {
                            default:
                            case DiagonalSplit.XnZp:
                            case DiagonalSplit.XpZp:
                                ReferencePicking.Face = SectorFace.Floor;
                                break;
                            case DiagonalSplit.XpZn:
                            case DiagonalSplit.XnZn:
                                ReferencePicking.Face = SectorFace.Floor_Triangle2;
                                break;
                        }
                    else
                        switch (ReferenceSector.Ceiling.DiagonalSplit)
                        {
                            default:
                            case DiagonalSplit.XnZp:
                            case DiagonalSplit.XpZp:
                                ReferencePicking.Face = SectorFace.Ceiling;
                                break;
                            case DiagonalSplit.XpZn:
                            case DiagonalSplit.XnZn:
                                ReferencePicking.Face = SectorFace.Ceiling_Triangle2;
                                break;
                        }
                }
            }

            /// <summary>
            /// Gets whether the pressed face belongs to the floor instead of the ceiling. The middle of a wall counts to the nearer of the two.
            /// </summary>
            public bool BelongsToFloor => ReferencePicking.BelongsToFloor;
        }
    }
}
