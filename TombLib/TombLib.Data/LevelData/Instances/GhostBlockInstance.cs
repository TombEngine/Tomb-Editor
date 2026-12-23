using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData
{
    public class GhostBlockInstance : SectorBasedObjectInstance, ISpatial, ICopyable
    {
        public SectorSurface Floor;
        public SectorSurface Ceiling;

        public bool SelectedFloor = true;
        public SectorEdge? SelectedCorner { get; set; }

        public VectorInt2 SectorPosition
        {
            get { return new VectorInt2(Area.X0, Area.Y0); }
            set { Area = new RectangleInt2(value.X, value.Y, value.X, value.Y); }
        }

        public Sector Sector => Room.Sectors[Area.X0, Area.Y0];
        public bool FloorIsQuad => Sector.Floor.IsQuad;
        public bool CeilingIsQuad => Sector.Ceiling.IsQuad;
        public bool FloorSplitToggled => Sector.Floor.SplitDirectionIsXEqualsZ;
        public bool CeilingSplitToggled => Sector.Ceiling.SplitDirectionIsXEqualsZ;

        /// <summary>
        /// Gets whether the offsets can move a floor and a ceiling of the sector. A full wall has none; on a diagonal wall they move the open half.
        /// </summary>
        public bool Editable => !Sector.IsFullWall;

        /// <summary>Gets whether the ghost block moves the collision of its sector.</summary>
        public bool Valid => ValidFloor || ValidCeiling;

        /// <summary>Gets whether the ghost block moves the floor of the collision.</summary>
        public bool ValidFloor => HasAnyOffset(GetActingOffsets(floor: true));

        /// <summary>Gets whether the ghost block moves the ceiling of the collision.</summary>
        public bool ValidCeiling => HasAnyOffset(GetActingOffsets(floor: false));

        /// <summary>Gets whether the ghost block has any offset, also one that has no effect in its sector.</summary>
        public bool HasOffsets => HasAnyOffset(Floor) || HasAnyOffset(Ceiling);

        /// <summary>
        /// Gets the offsets that move the collision away from the drawn surface: none on a full wall, and on a diagonal wall only those of the three corners of
        /// the open half (see <see cref="IsHiddenCorner"/>).
        /// </summary>
        /// <param name="floor">Whether to get the offsets of the floor instead of those of the ceiling.</param>
        /// <returns>The offsets of the four corners, in world units.</returns>
        public SectorSurface GetActingOffsets(bool floor)
        {
            if (!Editable)
                return default;

            SectorSurface offsets = floor ? Floor : Ceiling;

            if (Sector.IsDiagonalWall)
                offsets.SetHeight(Sector.Floor.DiagonalSplit.GetMainCorner(), 0);

            return offsets;
        }

        /// <summary>
        /// Gets whether a corner of the sector lies in the solid half of a diagonal wall only. The offset there has no effect; it is kept for when the wall is removed.
        /// </summary>
        /// <param name="corner">The corner.</param>
        /// <returns><see langword="true"/> when the corner has no floor and no ceiling.</returns>
        public bool IsHiddenCorner(SectorEdge corner)
            => Sector.IsDiagonalWall && corner == Sector.Floor.DiagonalSplit.GetMainCorner();

        private static bool HasAnyOffset(SectorSurface offsets)
            => offsets.XnZp != 0 || offsets.XpZp != 0 || offsets.XpZn != 0 || offsets.XnZn != 0;

        public GhostBlockInstance() : base(new RectangleInt2()) { }

        public override string ToString()
        {
            string text = "Ghost block in room '" + (Room?.ToString() ?? "NULL") + "' " +
                          "on sector [" + SectorPosition.X + ", " + SectorPosition.Y + "] ";
            return text;
        }

        public string InfoMessage()
        {
            float
                floorXnZp = Floor.XnZp / (float)Level.FullClickHeight,
                floorXpZp = Floor.XpZp / (float)Level.FullClickHeight,
                floorXpZn = Floor.XpZn / (float)Level.FullClickHeight,
                floorXnZn = Floor.XnZn / (float)Level.FullClickHeight,
                ceilingXnZp = Ceiling.XnZp / (float)Level.FullClickHeight,
                ceilingXpZp = Ceiling.XpZp / (float)Level.FullClickHeight,
                ceilingXpZn = Ceiling.XpZn / (float)Level.FullClickHeight,
                ceilingXnZn = Ceiling.XnZn / (float)Level.FullClickHeight;

            return "floor: (" + floorXnZp + ", " + floorXpZp + ", " + floorXpZn + ", " + floorXnZn + ")\n" +
                   "ceiling: (" + ceilingXnZp + ", " + ceilingXpZp + ", " + ceilingXpZn + ", " + ceilingXnZn + ")";
        }

        public void Move(int delta, bool? forceSurface = null)
        {
            if (SelectedCorner.HasValue)
                Move(SelectedCorner.Value, delta, forceSurface.HasValue ? forceSurface.Value : SelectedFloor);
            else
                for (int i = 0; i < 4; i++)
                    Move((SectorEdge)(i), delta, forceSurface.HasValue ? forceSurface.Value : SelectedFloor);
        }

        private void Move (SectorEdge edge, int delta, bool floor)
        {
            if (floor)
                switch (edge)
                {
                    case SectorEdge.XnZn: Floor.XnZn += delta; break;
                    case SectorEdge.XnZp: Floor.XnZp += delta; break;
                    case SectorEdge.XpZn: Floor.XpZn += delta; break;
                    case SectorEdge.XpZp: Floor.XpZp += delta; break;
                }
            else
                switch (edge)
                {
                    case SectorEdge.XnZn: Ceiling.XnZn += delta; break;
                    case SectorEdge.XnZp: Ceiling.XnZp += delta; break;
                    case SectorEdge.XpZn: Ceiling.XpZn += delta; break;
                    case SectorEdge.XpZp: Ceiling.XpZp += delta; break;
                }
        }

        public Vector3[] ControlPositions(bool floor, bool original = false, float margin = -16.0f)
        {
            var result = new Vector3[4];

            var localCenter = new Vector3(SectorPosition.X * Level.SectorSizeUnit + Level.HalfSectorSizeUnit, 0, SectorPosition.Y * Level.SectorSizeUnit + Level.HalfSectorSizeUnit);
            var type = floor ? SectorVerticalPart.QA : SectorVerticalPart.WS;

            var hXnZn = Sector.GetHeight(type, SectorEdge.XnZn) + (original ? 0 : (floor ? Floor : Ceiling).XnZn) + (floor ? -margin : margin);
            var hXpZp = Sector.GetHeight(type, SectorEdge.XpZp) + (original ? 0 : (floor ? Floor : Ceiling).XpZp) + (floor ? -margin : margin);
            var hXnZp = Sector.GetHeight(type, SectorEdge.XnZp) + (original ? 0 : (floor ? Floor : Ceiling).XnZp) + (floor ? -margin : margin);
            var hXpZn = Sector.GetHeight(type, SectorEdge.XpZn) + (original ? 0 : (floor ? Floor : Ceiling).XpZn) + (floor ? -margin : margin);

            var shift = new Vector3();

            for (int i = 0; i < 4; i++)
            {
                switch (i)
                {
                    case 0: shift.X = -Level.HalfSectorSizeUnit - margin; shift.Y = hXnZp; shift.Z =  Level.HalfSectorSizeUnit + margin; break;
                    case 1: shift.X =  Level.HalfSectorSizeUnit + margin; shift.Y = hXpZp; shift.Z =  Level.HalfSectorSizeUnit + margin; break;
                    case 2: shift.X =  Level.HalfSectorSizeUnit + margin; shift.Y = hXpZn; shift.Z = -Level.HalfSectorSizeUnit - margin; break;
                    case 3: shift.X = -Level.HalfSectorSizeUnit - margin; shift.Y = hXnZn; shift.Z = -Level.HalfSectorSizeUnit - margin; break;
                }
                result[i] = (Room?.WorldPos ?? new Vector3()) + (localCenter + shift);
            }
            return result;
        }

        public Vector3 Center(bool floor)
        {
            var pos = ControlPositions(floor);
            return (pos[0] + pos[1] + pos[2] + pos[3]) / 4.0f + new Vector3(0, 96.0f, 0);
        }

        public Matrix4x4[] ControlMatrixes(bool floor)
        {
            var rotIdentity = Matrix4x4.CreateFromYawPitchRoll(0f, 0f, 0f);
            var scIdentity = Matrix4x4.CreateScale(1.0f);
            var pos = ControlPositions(floor);

            return new Matrix4x4[4]
            {
                rotIdentity * scIdentity * Matrix4x4.CreateTranslation(pos[0]),
                rotIdentity * scIdentity * Matrix4x4.CreateTranslation(pos[1]),
                rotIdentity * scIdentity * Matrix4x4.CreateTranslation(pos[2]),
                rotIdentity * scIdentity * Matrix4x4.CreateTranslation(pos[3])
            };
        }

        public Matrix4x4 CenterMatrix(bool floor)
        {
            var rotIdentity = Matrix4x4.CreateFromYawPitchRoll(0f, 0f, 0f);
            var scIdentity  = Matrix4x4.CreateScale(1.0f);
            return rotIdentity * scIdentity * Matrix4x4.CreateTranslation(Center(floor));
        }
    }
}
