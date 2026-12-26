using System.Linq;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData
{
    public partial class GhostBlockInstance : SectorBasedObjectInstance, ISpatial, ICopyable
    {
        public SectorSurface Floor;
        public SectorSurface Ceiling;

        public bool SelectedFloor = true;
        private SectorEdge? _selectedCorner;

        /// <summary>
        /// Gets or sets the corner whose handle is selected, or <see langword="null"/> when the whole ghost block is. A corner that a change of the sector hides counts as not selected. Setting it
        /// selects the handle of the main half; <see cref="SelectHandle"/> selects any handle.
        /// </summary>
        public SectorEdge? SelectedCorner
        {
            get => _selectedCorner is { } corner && IsHandle(SelectedFloor, corner, SelectedHalf) ? corner : null;
            set
            {
                _selectedCorner = value;
                _selectedHalf = SurfaceHalf.Main;
            }
        }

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

        /// <summary>Gets whether the ghost block moves or cuts the floor of the collision.</summary>
        public bool ValidFloor => HasAnyOffset(GetActingOffsets(floor: true));

        /// <summary>Gets whether the ghost block moves or cuts the ceiling of the collision.</summary>
        public bool ValidCeiling => HasAnyOffset(GetActingOffsets(floor: false));

        /// <summary>Gets whether the ghost block has any offset or a diagonal of its own, also one that has no effect in its sector.</summary>
        public bool HasOffsets => HasAnyOffset(Floor) || HasAnyOffset(Ceiling);

        /// <summary>
        /// Gets the offsets that move the collision away from the drawn surface: none on a full wall, and on a diagonal wall only those of the three corners of
        /// the open half (see <see cref="IsHiddenCorner"/>).
        /// </summary>
        /// <param name="floor">Whether to get the offsets of the floor instead of those of the ceiling.</param>
        /// <returns>The offsets of the four corners, in world units, or those of two halves when the ghost block cuts the surface along a diagonal of its own.</returns>
        public SectorSurface GetActingOffsets(bool floor)
        {
            SectorSurface offsets = floor ? Floor : Ceiling;

            if (HasActingDiagonal(floor))
                return ActsAsWallHalf ? WithoutWallOffsets(offsets) : offsets;

            if (offsets.DiagonalSplit != DiagonalSplit.None)
                offsets = Sector.IsDiagonalWall ? GetOffsetsBesideWall(floor) : default;

            for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            {
                if (IsHiddenCorner(corner))
                    offsets.SetHeight(corner, 0);
            }

            return offsets;
        }

        /// <summary>
        /// Gets whether a corner of the sector has no floor and no ceiling: each corner of a full wall, and the corner that lies only in the solid half of a diagonal wall. The offset there
        /// has no effect and no handle; it is kept for when the wall is removed.
        /// </summary>
        /// <param name="corner">The corner.</param>
        /// <returns><see langword="true"/> when the corner is hidden in a wall.</returns>
        public bool IsHiddenCorner(SectorEdge corner)
            => Room is not null && Sector.IsAnyWall && (Sector.IsFullWall || corner == Sector.Floor.DiagonalSplit.GetMainCorner());

        private static bool HasAnyOffset(SectorSurface offsets)
            => offsets.DiagonalSplit != DiagonalSplit.None || offsets.XnZp != 0 || offsets.XpZp != 0 || offsets.XpZn != 0 || offsets.XnZn != 0;

        public GhostBlockInstance() : base(new RectangleInt2()) { }

        public override string ToString()
        {
            string text = "Ghost block in room '" + (Room?.ToString() ?? "NULL") + "' " +
                          "on sector [" + SectorPosition.X + ", " + SectorPosition.Y + "] ";
            return text;
        }

        public string InfoMessage()
        {
            if (Room is not null && !Editable)
                return "no effect in a full wall";

            return "floor: " + Describe(floor: true) + "\n" +
                   "ceiling: " + Describe(floor: false);

            string Describe(bool floor)
            {
                if (Room is null || !HasActingDiagonal(floor))
                    return "(" + Clicks(floor, half: null) + ")";

                return (ActsAsWallHalf ? "wall" : "(" + Clicks(floor, SurfaceHalf.Main) + ")") + " / (" + Clicks(floor, SurfaceHalf.Step) + ")" +
                    (ReplacesDrawnDiagonal(floor) ? "\nreplaces the drawn diagonal" : string.Empty);
            }

            string Clicks(bool floor, SurfaceHalf? half) => string.Join(", ", GetHandles(floor)
                .Where(handle => half is null || handle.Half == half)
                .Select(handle => (floor ? Floor : Ceiling).GetHeight(handle.Corner, handle.Half) / (float)Level.FullClickHeight));
        }

        public void Move(int delta, bool? forceSurface = null)
        {
            bool floor = forceSurface ?? SelectedFloor;

            if (SelectedCorner is { } corner)
            {
                MoveHandle(floor, corner, HasActingDiagonal(floor) ? SelectedHalf : GetUndividedHalf(floor), delta);
            }
            else if (HasActingDiagonal(floor))
            {
                if (!ActsAsWallHalf)
                    MoveWholeHalf(floor, SurfaceHalf.Main, delta);

                MoveWholeHalf(floor, SurfaceHalf.Step, delta);
            }
            else
            {
                MoveUndivided(floor, delta);
            }
        }

        /// <summary>
        /// Gets the points of the four handles in the world, in the order of <see cref="SectorEdge"/>. On a diagonal wall they follow the open half, on a diagonal step the main half; the
        /// point of a hidden corner (see <see cref="IsHiddenCorner"/>) has no handle.
        /// </summary>
        /// <param name="floor">Whether to get the points of the floor instead of those of the ceiling.</param>
        /// <param name="original">Whether to leave the offsets out, which gives the drawn corners.</param>
        /// <param name="margin">How far the points are away from the corner of the sector; a negative value moves them into the sector.</param>
        public Vector3[] ControlPositions(bool floor, bool original = false, float margin = -16.0f)
        {
            var result = new Vector3[4];

            var localCenter = new Vector3(SectorPosition.X * Level.SectorSizeUnit + Level.HalfSectorSizeUnit, 0, SectorPosition.Y * Level.SectorSizeUnit + Level.HalfSectorSizeUnit);
            SectorSurface surface = floor ? Sector.Floor : Sector.Ceiling;
            SectorSurface offsets = floor ? Floor : Ceiling;
            SurfaceHalf half = Sector.IsDiagonalWall ? SurfaceHalf.Step : SurfaceHalf.Main;

            float Height(SectorEdge corner)
                => surface.GetHeight(corner, half) + (original ? 0 : offsets.GetHeight(corner)) + (floor ? -margin : margin);

            var shift = new Vector3();

            for (int i = 0; i < 4; i++)
            {
                switch (i)
                {
                    case 0: shift.X = -Level.HalfSectorSizeUnit - margin; shift.Y = Height(SectorEdge.XnZp); shift.Z =  Level.HalfSectorSizeUnit + margin; break;
                    case 1: shift.X =  Level.HalfSectorSizeUnit + margin; shift.Y = Height(SectorEdge.XpZp); shift.Z =  Level.HalfSectorSizeUnit + margin; break;
                    case 2: shift.X =  Level.HalfSectorSizeUnit + margin; shift.Y = Height(SectorEdge.XpZn); shift.Z = -Level.HalfSectorSizeUnit - margin; break;
                    case 3: shift.X = -Level.HalfSectorSizeUnit - margin; shift.Y = Height(SectorEdge.XnZn); shift.Z = -Level.HalfSectorSizeUnit - margin; break;
                }
                result[i] = (Room?.WorldPos ?? new Vector3()) + (localCenter + shift);
            }
            return result;
        }

        /// <summary>
        /// Gets the point of the marker of the ghost block, above the middle of its handles.
        /// </summary>
        /// <param name="floor">Whether to get the point at the floor instead of the one at the ceiling.</param>
        public Vector3 Center(bool floor)
        {
            if (HasActingDiagonal(floor))
            {
                Vector3[] handles = [.. GetHandles(floor).Select(handle => GetHandlePosition(floor, handle.Corner, handle.Half, apart: false))];
                return (handles.Aggregate(Vector3.Add) / handles.Length) + new Vector3(0.0f, 96.0f, 0.0f);
            }

            var pos = ControlPositions(floor);

            // The corner in the solid half would pull the marker to the wall.
            if (Sector.IsDiagonalWall)
                pos = [.. pos.Where((_, corner) => !IsHiddenCorner((SectorEdge)corner))];

            return pos.Aggregate(Vector3.Add) / pos.Length + new Vector3(0, 96.0f, 0);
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
