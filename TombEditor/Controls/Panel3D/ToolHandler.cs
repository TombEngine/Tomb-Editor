#nullable enable

using System;
using System.Drawing;
using System.Linq;
using TombEditor.SectorEditing;
using TombEditor.Selection;
using TombEditor.Texturing;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Controls.Panel3D
{
    internal partial class Panel3D
    {
        private class ToolHandler
        {
            private readonly Panel3D _parent;
            private RoomHeightsSnapshot? _heightsBeforeDrag;
            private Point _referencePosition;
            private Point _newPosition;

            private Point GetQuantizedPosition(int x, int y) => new Point((int)(x * _parent.View.DragMouseSensitivity), (int)(y * _parent.View.DragMouseSensitivity));

            public float[,]? RandomHeightMap;

            public bool Engaged { get; private set; }
            public bool Dragged { get; private set; }
            public bool PositionDiffers(int x, int y) => _newPosition != GetQuantizedPosition(x, y);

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

            public ToolHandler(Panel3D parent)
            {
                _parent = parent;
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
            /// Gets whether a pressed face belongs to the floor instead of the ceiling. The middle of a wall counts to the nearer of the two.
            /// </summary>
            public bool BelongsToFloor(PickingResultSector picking, Room room)
            {
                ReferencePicking = picking;
                ReferenceRoom = room;
                RelocatePicking();

                return ReferencePicking.BelongsToFloor;
            }

            public void Engage(int refX, int refY, PickingResultSector refPicking, bool relocatePicking = true, Room? refRoom = null)
            {
                if (!Engaged)
                {
                    Engaged = true;
                    _referencePosition = new Point((int)(refX * _parent.View.DragMouseSensitivity), (int)(refY * _parent.View.DragMouseSensitivity));
                    _newPosition = _referencePosition;
                    ReferencePicking = refPicking;
                    ReferenceRoom = refRoom ?? _parent._selection.Value.Room!;

                    // Relocate picking may be not needed for texture operations (e.g. wall 4x4 painting)
                    if (relocatePicking)
                        RelocatePicking();

                    // Initialize data structures
                    _heightsBeforeDrag = new RoomHeightsSnapshot(ReferenceRoom);

                    RandomHeightMap = _parent._modes.Tool.Tool == EditorToolType.Terrain
                        ? TerrainHeightMap.Create(Math.Max(ReferenceRoom.NumXSectors, ReferenceRoom.NumZSectors), Random.Shared)
                        : null;
                }
            }

            public void Disengage()
            {
                if (Engaged)
                {
                    Engaged = false;
                    Dragged = false;
                    _parent._selection.Value.HighlightSectors(SectorSelection.None);
                    _parent.InvalidateRoom(ReferenceRoom);
                }
            }

            public Point? UpdateDragState(int newX, int newY, bool relative, bool highlightSelection = true)
            {
                var newPosition = GetQuantizedPosition(newX, newY);

                if (newPosition != _newPosition)
                {
                    Point delta;
                    if (relative)
                        delta = new Point(Math.Sign(_newPosition.X - newPosition.X), Math.Sign(_newPosition.Y - newPosition.Y));
                    else
                        delta = new Point(_referencePosition.X - newPosition.X, _referencePosition.Y - newPosition.Y);
                    _newPosition = newPosition;
                    Dragged = true;
                    if (highlightSelection)
                    {
                        ISelectionService selection = _parent._selection.Value;

                        selection.HighlightSectors(selection.Sectors);
                    }

                    _parent.InvalidateRoom(ReferenceRoom);
                    return delta;
                }
                else
                    return null;
            }

            public void DiscardEditedGeometry()
                => _heightsBeforeDrag?.Restore();
        }
    }
}
