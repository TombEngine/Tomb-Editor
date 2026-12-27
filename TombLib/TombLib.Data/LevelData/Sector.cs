#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData
{
    [Serializable]
    public class Sector : ICloneable
    {
        public enum SlopeCalculationMode
        {
            Legacy,
            TombEngine,
            FreeAngles
        }

        public const int MAX_EXTRA_SPLITS = 8;
        public static Sector Empty { get; } = new Sector();

        // The corners of the two floor triangles of a sector cut along each diagonal, in the order their normals are taken: along X = Z the triangle at the
        // corner XpZn, then the one at XnZp; along X = -Z the triangle at XpZp, then the one at XnZn.
        private static readonly SectorEdge[][] s_trianglesAlongXEqualsZ =
            [[SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn], [SectorEdge.XpZp, SectorEdge.XnZn, SectorEdge.XnZp]];
        private static readonly SectorEdge[][] s_trianglesAlongXEqualsMinusZ =
            [[SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn], [SectorEdge.XnZp, SectorEdge.XpZn, SectorEdge.XnZn]];

        public SectorType Type { get; set; } = SectorType.Floor;
        public SectorFlags Flags { get; set; } = SectorFlags.None;
        public bool ForceFloorSolid { get; set; } // If this is set to true, portals are overwritten for this sector.
        public List<SectorSplit> ExtraFloorSplits { get; } = new();
        public List<SectorSplit> ExtraCeilingSplits { get; } = new();
        private Dictionary<SectorFace, TextureArea> _faceTextures { get; } = new();

        public SectorSurface Floor;
        public SectorSurface Ceiling;

        public List<TriggerInstance> Triggers { get; } = new List<TriggerInstance>(); // This array is not supposed to be modified here.
        public PortalInstance FloorPortal { get; internal set; } = null; // This is not supposed to be modified here.
        public PortalInstance WallPortal { get; internal set; } = null; // This is not supposed to be modified here.
        public PortalInstance CeilingPortal { get; internal set; } = null; // This is not supposed to be modified here.

        public GhostBlockInstance GhostBlock { get; internal set; } = null; // If exists, adds invisible geometry to sector.

        private Sector()
        { }

        public Sector(int floor, int ceiling)
        {
            Floor.XnZp = Floor.XpZp = Floor.XpZn = Floor.XnZn = floor;
            Ceiling.XnZp = Ceiling.XpZp = Ceiling.XpZn = Ceiling.XnZn = ceiling;
        }

        public Sector Clone()
        {
            var result = new Sector
            {
                Type = Type,
                Flags = Flags,
                ForceFloorSolid = ForceFloorSolid,
                Floor = Floor,
                Ceiling = Ceiling
            };

            foreach (KeyValuePair<SectorFace, TextureArea> entry in _faceTextures)
                result._faceTextures[entry.Key] = entry.Value;

            foreach (SectorSplit split in ExtraFloorSplits)
                result.ExtraFloorSplits.Add((SectorSplit)split.Clone());

            foreach (SectorSplit split in ExtraCeilingSplits)
                result.ExtraCeilingSplits.Add((SectorSplit)split.Clone());

            return result;
        }

        object ICloneable.Clone() => Clone();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool HasFlag(SectorFlags flag)
        {
            return (Flags & flag) == flag;
        }

        public bool IsFullWall => Type == SectorType.BorderWall || (Type == SectorType.Wall && Floor.DiagonalSplit == DiagonalSplit.None);
        public bool IsAnyWall => Type != SectorType.Floor;
        public bool IsDiagonalWall => IsAnyWall && !IsFullWall;
        public bool IsAnyPortal => FloorPortal != null || CeilingPortal != null || WallPortal != null;
        public bool HasGhostBlock => GhostBlock != null;

        /// <summary>
        /// Gets whether the collision has a wall in the sector: a drawn one, or the wall that the ghost block has in one half. The diagonal of a wall in one half is that of the collision
        /// (<see cref="GetCollisionSurface"/>).
        /// </summary>
        public bool HasCollisionWall => IsAnyWall || GhostBlock?.ActsAsWallHalf == true;

        /// <summary>
        /// Gets the floor or the ceiling that the game collides with: the drawn surface, moved by the offsets of the ghost block of the sector and cut along its diagonal when it has one.
        /// </summary>
        /// <param name="floor">Whether to get the floor instead of the ceiling.</param>
        /// <returns>The surface, in world units.</returns>
        public SectorSurface GetCollisionSurface(bool floor)
        {
            SectorSurface surface = floor ? Floor : Ceiling;
            return HasGhostBlock ? surface.WithOffsets(GhostBlock.GetActingOffsets(floor)) : surface;
        }

        public bool SetFaceTexture(SectorFace face, TextureArea texture)
        {
            if (texture == TextureArea.None)
            {
                if (_faceTextures.ContainsKey(face))
                    _faceTextures.Remove(face);

                return true;
            }

            if (texture.TextureIsDegenerate)
                texture = TextureArea.Invisible;

            if (!_faceTextures.ContainsKey(face) || _faceTextures[face] != texture)
            {
                _faceTextures[face] = texture;
                return true;
            }
            else
                return false;
        }

        public TextureArea GetFaceTexture(SectorFace face)
        {
            return _faceTextures.GetValueOrDefault(face);
        }

        public Dictionary<SectorFace, TextureArea> GetFaceTextures()
        {
            return _faceTextures;
        }

        public IEnumerable<SectorVerticalPart> GetVerticals()
        {
            yield return SectorVerticalPart.QA;
            yield return SectorVerticalPart.WS;

            for (int i = 0; i < ExtraFloorSplits.Count; i++)
                yield return SectorVerticalPartExtensions.GetExtraFloorSplit(i);

            for (int i = 0; i < ExtraCeilingSplits.Count; i++)
                yield return SectorVerticalPartExtensions.GetExtraCeilingSplit(i);
        }

        public IEnumerable<PortalInstance> Portals
        {
            get
            {
                if (WallPortal != null)
                    yield return WallPortal;
                if (CeilingPortal != null)
                    yield return CeilingPortal;
                if (FloorPortal != null)
                    yield return FloorPortal;
            }
        }

        public void ReplaceGeometry(Level level, Sector replacement)
        {
            if (Type != SectorType.BorderWall) Type = replacement.Type;

            Flags = replacement.Flags;
            ForceFloorSolid = replacement.ForceFloorSolid;

            foreach (SectorFace face in replacement.GetFaceTextures().Keys.Union(_faceTextures.Keys))
            {
                var texture = replacement.GetFaceTexture(face);
                if (texture.TextureIsInvisible || level.Settings.Textures.Contains(texture.Texture))
                    SetFaceTexture(face, texture);
            }

            Floor = replacement.Floor;
            Ceiling = replacement.Ceiling;

            ExtraFloorSplits.Clear();
            ExtraFloorSplits.AddRange(replacement.ExtraFloorSplits);

            ExtraCeilingSplits.Clear();
            ExtraCeilingSplits.AddRange(replacement.ExtraCeilingSplits);
        }

        /// <summary>
        /// Tells whether this sector and another one agree in everything that <see cref="ReplaceGeometry"/> takes over: kind, flags, heights, splits and face textures.
        /// </summary>
        public bool HasSameGeometry(Sector other)
        {
            return HasSameShape(other) &&
                _faceTextures.Count == other._faceTextures.Count &&
                _faceTextures.All(entry => other._faceTextures.TryGetValue(entry.Key, out TextureArea texture) && texture == entry.Value);
        }

        /// <summary>
        /// Tells whether this sector and another one agree in kind, flags, heights and splits. Their textures can differ.
        /// </summary>
        public bool HasSameShape(Sector other)
        {
            return Type == other.Type && Flags == other.Flags && ForceFloorSolid == other.ForceFloorSolid &&
                Floor.Equals(other.Floor) && Ceiling.Equals(other.Ceiling) &&
                HaveSameHeights(ExtraFloorSplits, other.ExtraFloorSplits) && HaveSameHeights(ExtraCeilingSplits, other.ExtraCeilingSplits);
        }

        private static bool HaveSameHeights(List<SectorSplit> splits, List<SectorSplit> others)
            => splits.Select(split => (split.XnZp, split.XpZp, split.XpZn, split.XnZn))
                .SequenceEqual(others.Select(split => (split.XnZp, split.XpZp, split.XpZn, split.XnZn)));

        public int GetHeight(SectorVerticalPart vertical, SectorEdge edge)
        {
            switch (vertical)
            {
                case SectorVerticalPart.QA:
                    return Floor.GetHeight(edge);
                case SectorVerticalPart.WS:
                    return Ceiling.GetHeight(edge);
            }

            if (vertical.IsExtraFloorSplit())
            {
                int index = vertical.GetExtraSplitIndex();
                SectorSplit? split = ExtraFloorSplits.ElementAtOrDefault(index);

                if (split is null)
                    return int.MinValue;

                return split.GetEdge(edge);
            }

            if (vertical.IsExtraCeilingSplit())
            {
                int index = vertical.GetExtraSplitIndex();
                SectorSplit? split = ExtraCeilingSplits.ElementAtOrDefault(index);

                if (split is null)
                    return int.MaxValue;

                return split.GetEdge(edge);
            }

            throw new ArgumentOutOfRangeException();
        }

        public void SetHeight(SectorVerticalPart vertical, SectorEdge edge, int newValue)
        {
            if (newValue is int.MinValue or int.MaxValue)
                return;

            switch (vertical)
            {
                case SectorVerticalPart.QA:
                    Floor.SetHeight(edge, newValue);
                    return;
                case SectorVerticalPart.WS:
                    Ceiling.SetHeight(edge, newValue);
                    return;
            }

            if (vertical.IsExtraFloorSplit())
            {
                SectorSplit? existingSplit = ExtraFloorSplits.ElementAtOrDefault(vertical.GetExtraSplitIndex());

                if (existingSplit is null)
                {
                    if (!IsValidNextSplit(vertical))
                        return;

                    existingSplit = ExtraFloorSplits.AddAndReturn(new SectorSplit(Floor.Min));
                }

                existingSplit.SetEdge(edge, newValue);
            }
            else if (vertical.IsExtraCeilingSplit())
            {
                SectorSplit? existingSplit = ExtraCeilingSplits.ElementAtOrDefault(vertical.GetExtraSplitIndex());

                if (existingSplit is null)
                {
                    if (!IsValidNextSplit(vertical))
                        return;

                    existingSplit = ExtraCeilingSplits.AddAndReturn(new SectorSplit(Ceiling.Max));
                }

                existingSplit.SetEdge(edge, newValue);
            }
        }

        public bool IsValidNextSplit(SectorVerticalPart vertical)
        {
            if (vertical.IsExtraFloorSplit())
                return vertical.GetExtraSplitIndex() == ExtraFloorSplits.Count;
            else if (vertical.IsExtraCeilingSplit())
                return vertical.GetExtraSplitIndex() == ExtraCeilingSplits.Count;
            else
                return false;
        }

        public bool SplitExists(SectorVerticalPart vertical)
        {
            if (vertical.IsExtraFloorSplit())
                return ExtraFloorSplits.ElementAtOrDefault(vertical.GetExtraSplitIndex()) is not null;
            else if (vertical.IsExtraCeilingSplit())
                return ExtraCeilingSplits.ElementAtOrDefault(vertical.GetExtraSplitIndex()) is not null;
            else
                return false;
        }

        private void MirrorWallTexture(SectorFace oldFace, Func<SectorFace, FaceShape>? oldFaceIsTriangle)
        {
            if (!_faceTextures.TryGetValue(oldFace, out TextureArea area))
                return;

            if (oldFaceIsTriangle is null)
                throw new ArgumentNullException(nameof(oldFaceIsTriangle), "Mirroring a sector with wall textures needs the old shapes of its faces.");

            switch (oldFaceIsTriangle(oldFace))
            {
                case FaceShape.Triangle:
                    Swap.Do(ref area.TexCoord0, ref area.TexCoord1);

                    // A triangle shows three corners, but a texture from when the wall was a square still has its fourth. With two of the others swapped, the four would cross and have no area,
                    // and a texture without an area becomes the invisible one as soon as it is set again.
                    area.TexCoord3 = area.TexCoord2;
                    break;
                case FaceShape.Quad:
                    Swap.Do(ref area.TexCoord0, ref area.TexCoord3);
                    Swap.Do(ref area.TexCoord1, ref area.TexCoord2);
                    break;
            }

            _faceTextures[oldFace] = area;
        }

        // Rotates and mirrors a sector according to a given transformation. The transformation can be combination of rotations and mirrors
        // but all possible transformation essentially are boiled down to a mirror on the x axis and a rotation afterwards.
        // Thus all that needs to be handled is mirroring on x and a single counterclockwise rotation (perhaps multiple times in a row).
        // When mirroring is done, a oldFaceIsTriangle must be provided that can return the previous shape of texture faces.
        // Set "onlyFloor" to true, to only modify the floor.
        // Set "onlyFloor" to false, to only modify the ceiling.
        // The floor or the ceiling can be drawn as triangles although it does not fold, beside a triangular portal. oldFaceCut then gives the diagonal that a face was cut along
        // (RoomGeometry.IsCutAlongXEqualsZ), so that its textures turn as triangles.
        public void Transform(RectTransformation transformation, bool? onlyFloor = null, Func<SectorFace, FaceShape>? oldFaceIsTriangle = null, Func<SectorFace, bool?>? oldFaceCut = null)
        {
            // Rotate sector flags
            if (transformation.MirrorX)
                Flags =
                    (Flags & ~(SectorFlags.ClimbPositiveX | SectorFlags.ClimbNegativeX)) |
                    ((Flags & SectorFlags.ClimbPositiveX) != SectorFlags.None ? SectorFlags.ClimbNegativeX : SectorFlags.None) |
                    ((Flags & SectorFlags.ClimbNegativeX) != SectorFlags.None ? SectorFlags.ClimbPositiveX : SectorFlags.None);

            for (int i = 0; i < transformation.QuadrantRotation; ++i)
                Flags =
                    (Flags & ~(SectorFlags.ClimbPositiveX | SectorFlags.ClimbPositiveZ | SectorFlags.ClimbNegativeX | SectorFlags.ClimbNegativeZ)) |
                    ((Flags & SectorFlags.ClimbPositiveX) != SectorFlags.None ? SectorFlags.ClimbPositiveZ : SectorFlags.None) |
                    ((Flags & SectorFlags.ClimbPositiveZ) != SectorFlags.None ? SectorFlags.ClimbNegativeX : SectorFlags.None) |
                    ((Flags & SectorFlags.ClimbNegativeX) != SectorFlags.None ? SectorFlags.ClimbNegativeZ : SectorFlags.None) |
                    ((Flags & SectorFlags.ClimbNegativeZ) != SectorFlags.None ? SectorFlags.ClimbPositiveX : SectorFlags.None);

            // Rotate sector geometry
            bool? oldFloorCut = Floor.IsQuad
                ? oldFaceCut?.Invoke(SectorFace.Floor) ?? oldFaceCut?.Invoke(SectorFace.Floor_Triangle2)
                : Floor.SplitDirectionIsXEqualsZWithDiagonalSplit;

            if (onlyFloor != false)
            {
                Floor.Transform(transformation);

                for (int i = 0; i < ExtraFloorSplits.Count; i++)
                {
                    SectorSplit? split = ExtraFloorSplits[i];
                    transformation.TransformValueDiagonalQuad(ref split.XpZp, ref split.XnZp, ref split.XnZn, ref split.XpZn);
                }

            }

            bool? oldCeilingCut = Ceiling.IsQuad
                ? oldFaceCut?.Invoke(SectorFace.Ceiling) ?? oldFaceCut?.Invoke(SectorFace.Ceiling_Triangle2)
                : Ceiling.SplitDirectionIsXEqualsZWithDiagonalSplit;

            if (onlyFloor != true)
            {
                Ceiling.Transform(transformation);

                for (int i = 0; i < ExtraCeilingSplits.Count; i++)
                {
                    SectorSplit? split = ExtraCeilingSplits[i];
                    transformation.TransformValueDiagonalQuad(ref split.XpZp, ref split.XnZp, ref split.XnZn, ref split.XpZn);
                }

            }

            GhostBlock?.TransformOffsets(transformation, onlyFloor);

            // Rotate applied textures
            if (onlyFloor != false)
            {
                // Fix lower wall textures
                if (transformation.MirrorX)
                {
                    var faces = _faceTextures.Where(pair => pair.Key.IsFloorWall()).Select(pair => pair.Key).ToList();

                    for (int i = 0; i < faces.Count; i++)
                        MirrorWallTexture(faces[i], oldFaceIsTriangle);
                }

                transformation.TransformValueQuad(_faceTextures, SectorFace.Wall_PositiveX_QA, SectorFace.Wall_PositiveZ_QA, SectorFace.Wall_NegativeX_QA, SectorFace.Wall_NegativeZ_QA);

                for (int i = 0; i < ExtraFloorSplits.Count; i++)
                {
                    transformation.TransformValueQuad(_faceTextures,
                        SectorFaceExtensions.GetExtraFloorSplitFace(Direction.PositiveX, i),
                        SectorFaceExtensions.GetExtraFloorSplitFace(Direction.PositiveZ, i),
                        SectorFaceExtensions.GetExtraFloorSplitFace(Direction.NegativeX, i),
                        SectorFaceExtensions.GetExtraFloorSplitFace(Direction.NegativeZ, i));
                }

                // Fix floor textures
                if (oldFloorCut is not bool isFloorCutAlongXEqualsZ)
                {
                    if (_faceTextures.ContainsKey(SectorFace.Floor))
                        _faceTextures[SectorFace.Floor] = _faceTextures[SectorFace.Floor].Transform(transformation * new RectTransformation { QuadrantRotation = 2 });
                }
                else
                {
                    // Mirror
                    if (transformation.MirrorX)
                    {
                        _faceTextures.TrySwap(SectorFace.Floor, SectorFace.Floor_Triangle2);

                        if (_faceTextures.ContainsKey(SectorFace.Floor))
                        {
                            TextureArea floor = _faceTextures[SectorFace.Floor];
                            Swap.Do(ref floor.TexCoord0, ref floor.TexCoord2);
                            _faceTextures[SectorFace.Floor] = floor;
                        }

                        if (_faceTextures.ContainsKey(SectorFace.Floor_Triangle2))
                        {
                            TextureArea floorTriangle2 = _faceTextures[SectorFace.Floor_Triangle2];
                            Swap.Do(ref floorTriangle2.TexCoord0, ref floorTriangle2.TexCoord2);
                            _faceTextures[SectorFace.Floor_Triangle2] = floorTriangle2;
                        }

                        if (Floor.DiagonalSplit != DiagonalSplit.None) // REMOVE this when we have better diaognal steps.
                            _faceTextures.TrySwap(SectorFace.Floor, SectorFace.Floor_Triangle2);

                        isFloorCutAlongXEqualsZ = !isFloorCutAlongXEqualsZ;
                    }

                    // Rotation
                    for (int i = 0; i < transformation.QuadrantRotation; ++i)
                    {
                        if (!isFloorCutAlongXEqualsZ)
                            _faceTextures.TrySwap(SectorFace.Floor, SectorFace.Floor_Triangle2);
                        if (Floor.DiagonalSplit != DiagonalSplit.None) // REMOVE this when we have better diaognal steps.
                            _faceTextures.TrySwap(SectorFace.Floor, SectorFace.Floor_Triangle2);

                        isFloorCutAlongXEqualsZ = !isFloorCutAlongXEqualsZ;
                    }
                }
            }
            if (onlyFloor != true)
            {
                // Fix upper wall textures
                if (transformation.MirrorX)
                {
                    var faces = _faceTextures.Where(pair => pair.Key.IsCeilingWall()).Select(pair => pair.Key).ToList();

                    for (int i = 0; i < faces.Count; i++)
                        MirrorWallTexture(faces[i], oldFaceIsTriangle);
                }

                transformation.TransformValueQuad(_faceTextures, SectorFace.Wall_PositiveX_WS, SectorFace.Wall_PositiveZ_WS, SectorFace.Wall_NegativeX_WS, SectorFace.Wall_NegativeZ_WS);

                for (int i = 0; i < ExtraCeilingSplits.Count; i++)
                {
                    transformation.TransformValueQuad(_faceTextures,
                        SectorFaceExtensions.GetExtraCeilingSplitFace(Direction.PositiveX, i),
                        SectorFaceExtensions.GetExtraCeilingSplitFace(Direction.PositiveZ, i),
                        SectorFaceExtensions.GetExtraCeilingSplitFace(Direction.NegativeX, i),
                        SectorFaceExtensions.GetExtraCeilingSplitFace(Direction.NegativeZ, i));
                }

                // Fix ceiling textures
                if (oldCeilingCut is not bool isCeilingCutAlongXEqualsZ)
                {
                    if (_faceTextures.ContainsKey(SectorFace.Ceiling))
                        _faceTextures[SectorFace.Ceiling] = _faceTextures[SectorFace.Ceiling].Transform(transformation * new RectTransformation { QuadrantRotation = 2 });
                }
                else
                {
                    // Mirror
                    if (transformation.MirrorX)
                    {
                        _faceTextures.TrySwap(SectorFace.Ceiling, SectorFace.Ceiling_Triangle2);

                        if (_faceTextures.ContainsKey(SectorFace.Ceiling))
                        {
                            TextureArea ceiling = _faceTextures[SectorFace.Ceiling];
                            Swap.Do(ref ceiling.TexCoord0, ref ceiling.TexCoord2);
                            _faceTextures[SectorFace.Ceiling] = ceiling;
                        }

                        if (_faceTextures.ContainsKey(SectorFace.Ceiling_Triangle2))
                        {
                            TextureArea ceilingTriangle2 = _faceTextures[SectorFace.Ceiling_Triangle2];
                            Swap.Do(ref ceilingTriangle2.TexCoord0, ref ceilingTriangle2.TexCoord2);
                            _faceTextures[SectorFace.Ceiling_Triangle2] = ceilingTriangle2;
                        }

                        if (Ceiling.DiagonalSplit != DiagonalSplit.None) // REMOVE this when we have better diaognal steps.
                            _faceTextures.TrySwap(SectorFace.Ceiling, SectorFace.Ceiling_Triangle2);

                        isCeilingCutAlongXEqualsZ = !isCeilingCutAlongXEqualsZ;
                    }

                    // Rotation
                    for (int i = 0; i < transformation.QuadrantRotation; ++i)
                    {
                        if (!isCeilingCutAlongXEqualsZ)
                            _faceTextures.TrySwap(SectorFace.Ceiling, SectorFace.Ceiling_Triangle2);
                        if (Ceiling.DiagonalSplit != DiagonalSplit.None) // REMOVE this when we have better diaognal steps.
                            _faceTextures.TrySwap(SectorFace.Ceiling, SectorFace.Ceiling_Triangle2);

                        isCeilingCutAlongXEqualsZ = !isCeilingCutAlongXEqualsZ;
                    }
                }
            }
            if (onlyFloor == null)
            {
                if (transformation.MirrorX)
                {
                    MirrorWallTexture(SectorFace.Wall_PositiveX_Middle, oldFaceIsTriangle);
                    MirrorWallTexture(SectorFace.Wall_PositiveZ_Middle, oldFaceIsTriangle);
                    MirrorWallTexture(SectorFace.Wall_NegativeX_Middle, oldFaceIsTriangle);
                    MirrorWallTexture(SectorFace.Wall_NegativeZ_Middle, oldFaceIsTriangle);
                    MirrorWallTexture(SectorFace.Wall_Diagonal_Middle, oldFaceIsTriangle);
                }

                transformation.TransformValueQuad(_faceTextures, SectorFace.Wall_PositiveX_Middle, SectorFace.Wall_PositiveZ_Middle, SectorFace.Wall_NegativeX_Middle, SectorFace.Wall_NegativeZ_Middle);
            }
        }

        /// <summary>
        /// Puts the heights of the sector in order: the floor is not above the ceiling, a detached step half is not past its main half at both ends of the diagonal, the extra floor splits go down
        /// from the floor and the extra ceiling splits go up from the ceiling. The floor gives way to the ceiling. One call is enough: a second one changes nothing.
        /// </summary>
        /// <param name="vertical">A part of the floor or of the ceiling to put only that surface and its splits in order, or <see langword="null"/> for both.</param>
        /// <param name="snapHeight">The step that the heights are rounded to, in world units; zero or less does not round.</param>
        public void FixHeights(SectorVerticalPart? vertical = null, int snapHeight = 0)
        {
            // A diagonal ceiling is compared with the highest corner of the floor, so all of the floor comes first.
            if (vertical is null || vertical.Value.IsOnFloor())
            {
                for (SectorEdge i = 0; i < SectorEdge.Count; i++)
                    FixFloorHeight(i, snapHeight);

                FixStepHalf(ref Floor, isFloor: true, snapHeight);
            }

            if (vertical is null || vertical.Value.IsOnCeiling())
            {
                for (SectorEdge i = 0; i < SectorEdge.Count; i++)
                    FixCeilingHeight(i, snapHeight);

                FixStepHalf(ref Ceiling, isFloor: false, snapHeight);
            }
        }

        public void FixHeight(SectorEdge edge, SectorVerticalPart? vertical = null, int snapHeight = 0)
        {
            if (vertical is null || vertical.Value.IsOnFloor())
            {
                FixFloorHeight(edge, snapHeight);
                FixStepHalf(ref Floor, isFloor: true, snapHeight);
            }

            if (vertical is null || vertical.Value.IsOnCeiling())
            {
                FixCeilingHeight(edge, snapHeight);
                FixStepHalf(ref Ceiling, isFloor: false, snapHeight);
            }
        }

        private void FixFloorHeight(SectorEdge edge, int snapHeight)
        {
            int floorHeight = Floor.DiagonalSplit != DiagonalSplit.None
                ? Math.Min(Floor.GetHeight(edge), Ceiling.Min)
                : Math.Min(Floor.GetHeight(edge), Ceiling.StepHalfDetached ? Ceiling.GetActualMin(edge) : Ceiling.GetHeight(edge));

            if (snapHeight > 0)
                floorHeight = (int)Math.Round((double)floorHeight / snapHeight) * snapHeight;

            Floor.SetHeight(edge, floorHeight);

            // The splits go down from the floor, so they come after it.
            for (int i = 0; i < ExtraFloorSplits.Count; i++)
            {
                SectorVerticalPart splitVertical = SectorVerticalPartExtensions.GetExtraFloorSplit(i);
                SectorVerticalPart lastSectorVertical = i == 0 ? SectorVerticalPart.QA : SectorVerticalPartExtensions.GetExtraFloorSplit(i - 1);
                int newHeight = Math.Min(GetHeight(splitVertical, edge), GetHeight(lastSectorVertical, edge));

                if (snapHeight > 0)
                    newHeight = (int)Math.Round((double)newHeight / snapHeight) * snapHeight;

                SetHeight(splitVertical, edge, newHeight);
            }
        }

        private void FixCeilingHeight(SectorEdge edge, int snapHeight)
        {
            int ceilingHeight = Ceiling.DiagonalSplit != DiagonalSplit.None
                ? Math.Max(Ceiling.GetHeight(edge), Floor.Max)
                : Math.Max(Ceiling.GetHeight(edge), Floor.StepHalfDetached ? Floor.GetActualMax(edge) : Floor.GetHeight(edge));

            if (snapHeight > 0)
                ceilingHeight = (int)Math.Round((double)ceilingHeight / snapHeight) * snapHeight;

            Ceiling.SetHeight(edge, ceilingHeight);

            // The splits go up from the ceiling, so they come after it.
            for (int i = 0; i < ExtraCeilingSplits.Count; i++)
            {
                SectorVerticalPart splitVertical = SectorVerticalPartExtensions.GetExtraCeilingSplit(i);
                SectorVerticalPart lastSectorVertical = i == 0 ? SectorVerticalPart.WS : SectorVerticalPartExtensions.GetExtraCeilingSplit(i - 1);
                int newHeight = Math.Max(GetHeight(splitVertical, edge), GetHeight(lastSectorVertical, edge));

                if (snapHeight > 0)
                    newHeight = (int)Math.Round((double)newHeight / snapHeight) * snapHeight;

                SetHeight(splitVertical, edge, newHeight);
            }
        }

        /// <summary>
        /// Keeps a detached step half where it can be drawn and stood on. On a diagonal step the halves may cross, so the step half may be past the main half (above it on a floor, below it on a
        /// ceiling) at one end of the diagonal, but not at both: that is the step turned round. The end that is less far past goes back to the main half then. The step half also stays on its
        /// side of the other surface. On a diagonal wall it is never past the wall's own corners. A flat step half that is past the main half at one end gets heights of its own, so that the wall
        /// beyond the crossing is drawn (<see cref="SectorSurface.HasReverseWall"/>).
        /// </summary>
        private void FixStepHalf(ref SectorSurface surface, bool isFloor, int snapHeight)
        {
            if (!surface.StepHalfDetached)
            {
                if (IsAnyWall || !surface.IsPastMainHalfAtOneEnd(isFloor))
                    return;

                surface.DetachStepHalf();
            }

            (SectorEdge lowXEnd, SectorEdge highXEnd) = surface.DiagonalSplit.GetDiagonalCorners();
            (int atLowXEnd, int atHighXEnd) = surface.GetStepDiagonal();

            if (!IsAnyWall)
            {
                atLowXEnd = isFloor ? Math.Min(atLowXEnd, Ceiling.Min) : Math.Max(atLowXEnd, Floor.Max);
                atHighXEnd = isFloor ? Math.Min(atHighXEnd, Ceiling.Min) : Math.Max(atHighXEnd, Floor.Max);
                surface.SetStepDiagonal(atLowXEnd, atHighXEnd);
            }

            (int depthAtLowXEnd, int depthAtHighXEnd) = surface.GetStepDepth(isFloor);
            bool isTurnedRound = depthAtLowXEnd < 0 && depthAtHighXEnd < 0;

            if (depthAtLowXEnd < 0 && (IsAnyWall || (isTurnedRound && depthAtLowXEnd >= depthAtHighXEnd)))
                atLowXEnd = surface.GetHeight(lowXEnd);

            if (depthAtHighXEnd < 0 && (IsAnyWall || (isTurnedRound && depthAtHighXEnd >= depthAtLowXEnd)))
                atHighXEnd = surface.GetHeight(highXEnd);

            // The main half is already snapped, so rounding cannot move an end past it that is not.
            if (snapHeight > 0)
            {
                atLowXEnd = (int)Math.Round((double)atLowXEnd / snapHeight) * snapHeight;
                atHighXEnd = (int)Math.Round((double)atHighXEnd / snapHeight) * snapHeight;
            }

            surface.SetStepDiagonal(atLowXEnd, atHighXEnd);
        }

        /// <summary>
        /// Gets the normals of the two triangles of the floor, in the order of <see cref="GetFloorTriangles"/>. The triangles are made of the stored corners;
        /// a detached step half is a plane of its own, so its triangle takes the step half's heights.
        /// </summary>
        public Vector3[] GetFloorTriangleNormals()
        {
            SectorEdge[][] triangles = GetFloorTriangles();
            var normals = new Vector3[2];

            for (int triangle = 0; triangle < 2; triangle++)
            {
                SectorEdge[] corners = triangles[triangle];

                normals[triangle] = Plane.CreateFromVertices(
                    GetFloorTrianglePoint(corners, 0), GetFloorTrianglePoint(corners, 1), GetFloorTrianglePoint(corners, 2)).Normal;
            }

            return normals;
        }

        /// <summary>
        /// Gets the lowest point of a triangle of the floor (<see cref="GetFloorTriangles"/>), or <c>0</c> for a triangle index other than 0 and 1.
        /// </summary>
        public int GetTriangleMinimumFloorPoint(int triangle)
        {
            if (triangle != 0 && triangle != 1)
                return 0;

            SectorEdge[] corners = GetFloorTriangles()[triangle];
            return Math.Min(Math.Min(GetFloorTriangleHeight(corners, 0), GetFloorTriangleHeight(corners, 1)), GetFloorTriangleHeight(corners, 2));
        }

        /// <summary>
        /// Gets the corners of the two triangles of the floor, each in the order its normal is taken. The triangles are cut along the diagonal of
        /// <see cref="SectorSurface.SplitDirectionIsXEqualsZWithDiagonalSplit"/>. With a diagonal along X = Z, the first triangle has the corner at positive X and negative Z; otherwise it has the corner at positive X and positive Z.
        /// </summary>
        private SectorEdge[][] GetFloorTriangles()
        {
            return Floor.SplitDirectionIsXEqualsZWithDiagonalSplit ? s_trianglesAlongXEqualsZ : s_trianglesAlongXEqualsMinusZ;
        }

        /// <summary>
        /// Gets the height of a corner of a floor triangle: the stored corner, or, when the step half is detached and the triangle is the step half, the
        /// step half's height there.
        /// </summary>
        private int GetFloorTriangleHeight(SectorEdge[] corners, int index)
        {
            if (!Floor.StepHalfDetached)
                return Floor.GetHeight(corners[index]);

            SurfaceHalf half = Array.IndexOf(corners, Floor.DiagonalSplit.GetApex()) >= 0 ? SurfaceHalf.Step : SurfaceHalf.Main;
            return Floor.GetHeight(corners[index], half);
        }

        /// <summary>
        /// Gets a corner of a floor triangle as a point of a sector with X across and Z down from the corner at negative X and positive Z, one sector
        /// being 1024 units.
        /// </summary>
        private Vector3 GetFloorTrianglePoint(SectorEdge[] corners, int index)
        {
            float x = corners[index] is SectorEdge.XpZp or SectorEdge.XpZn ? 1024 : 0;
            float z = corners[index] is SectorEdge.XpZn or SectorEdge.XnZn ? -1024 : 0;

            return new Vector3(x, GetFloorTriangleHeight(corners, index), z);
        }

        /// <summary>
        /// Gets the direction Lara slides on each triangle of the floor, by the face it is drawn as: index 0 is <see cref="SectorFace.Floor"/> and index 1
        /// is <see cref="SectorFace.Floor_Triangle2"/>. <see cref="Direction.None"/> is no slide. The step half of a diagonal step or wall does not slide
        /// unless it is detached and steep.
        /// </summary>
        public Direction[] GetFloorTriangleSlopeDirections(SlopeCalculationMode mode)
        {
            var normals = GetFloorTriangleNormals();

            // Initialize slope directions as unslidable by default (EntireFace means unslidable in our case).

            var slopeDirections = new Direction[2] { Direction.None, Direction.None };

            if (!Floor.HasSlope(mode))
                return slopeDirections;

            if (Floor.StepHalfDetached)
            {
                // Both halves are planes cut along the diagonal of the split; each face takes the slope of its own triangle.
                for (int face = 0; face < 2; face++)
                {
                    SurfaceHalf half = Floor.HalfOf(face == 0 ? SectorFace.Floor : SectorFace.Floor_Triangle2);
                    SectorEdge ownCorner = Floor.DiagonalSplit.GetOwnCorner(half);
                    int triangle = Array.IndexOf(GetFloorTriangles()[0], ownCorner) >= 0 ? 0 : 1;

                    slopeDirections[face] = GetSlopeDirection(normals[triangle], mode);
                }

                return slopeDirections;
            }

            for (int i = 0; i < (Floor.IsQuad ? 1 : 2); i++) // If floor is quad, we don't solve second triangle
                slopeDirections[i] = GetSlopeDirection(normals[i], mode);

            // We swap triangle directions for XpZn and XnZp cases, because in these cases
            // triangle indices are inverted.
            // For other cases, we move slide direction triangle to proper one accordingly to
            // step slant value encoded in corner heights.

            if (Floor.DiagonalSplit != DiagonalSplit.None)
            {
                switch (Floor.DiagonalSplit)
                {
                    case DiagonalSplit.XpZn:
                        slopeDirections[1] = slopeDirections[0];
                        slopeDirections[0] = Direction.None;
                        break;

                    case DiagonalSplit.XnZp:
                        if (!Floor.IsQuad)
                        {
                            slopeDirections[0] = slopeDirections[1];
                            slopeDirections[1] = Direction.None;
                        }
                        break;

                    case DiagonalSplit.XnZn:
                        if (Floor.IsQuad)
                        {
                            slopeDirections[1] = slopeDirections[0];
                            slopeDirections[0] = Direction.None;
                        }
                        else
                            slopeDirections[0] = Direction.None;
                        break;

                    case DiagonalSplit.XpZp:
                        if (!Floor.IsQuad)
                            slopeDirections[1] = Direction.None;
                        break;
                }
            }

            return slopeDirections;
        }

        /// <summary>
        /// Gets the direction Lara slides on a plane by the engines' tilt rule, or <see cref="Direction.None"/>.
        /// </summary>
        private static Direction GetSlopeDirection(Vector3 normal, SlopeCalculationMode mode)
        {
            Direction direction = Direction.None;

            if (mode == SlopeCalculationMode.Legacy)
            {
                // Use legacy tilt mode calculation from TEN, as it's more consistent.

                var scaledNormal = -normal;

                var tilt = new Vector2(
                    (float)(Math.Round(scaledNormal.X, MidpointRounding.AwayFromZero) * 4.0f),
                    (float)(Math.Round(scaledNormal.Z, MidpointRounding.AwayFromZero) * 4.0f));

                if (tilt.X > 2)
                    direction = Direction.NegativeX;
                else if (tilt.X < -2)
                    direction = Direction.PositiveX;

                if (tilt.Y > 2 && tilt.Y > Math.Abs(tilt.X))
                    direction = Direction.NegativeZ;
                else if (tilt.Y < -2 && -tilt.Y > Math.Abs(tilt.X))
                    direction = Direction.PositiveZ;
            }
            else if (mode == SlopeCalculationMode.TombEngine)
            {
                // Scale normal to original fake plane length.

                float scaleFactor = 1.0f / normal.Y;
                var scaledNormal = normal * scaleFactor;

                var tilt = new Vector2(
                    (float)(Math.Round(scaledNormal.X, MidpointRounding.AwayFromZero) * 4.0f),
                    (float)(Math.Round(scaledNormal.Z, MidpointRounding.AwayFromZero) * 4.0f)) * -1.0f;

                // TEN does additional slope angle calculation to account for sub-click geometry.

                if (SectorSurface.IsSlide(scaledNormal.X * Level.SectorSizeUnit, scaledNormal.Z * Level.SectorSizeUnit, mode))
                {
                    if (tilt.X > 2)
                        direction = Direction.NegativeX;
                    else if (tilt.X < -2)
                        direction = Direction.PositiveX;

                    if (tilt.Y > 2 && tilt.Y > Math.Abs(tilt.X))
                        direction = Direction.NegativeZ;
                    else if (tilt.Y < -2 && -tilt.Y > Math.Abs(tilt.X))
                        direction = Direction.PositiveZ;
                }
            }

            return direction;
        }
    }
}
