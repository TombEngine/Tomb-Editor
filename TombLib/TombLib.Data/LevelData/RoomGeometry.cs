#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorGeometry;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData
{
    public class RoomGeometry
    {
        // EditorUV Map:
        //                      | +Y
        //   ################## | ##################
        //   ###   Triangle   # | #                #
        //   #  ###    Split  # | #                #
        //   #     ###        # | #      Quad      #
        //   #        ###     # | #      Face      #
        //   #           ###  # | #                #
        //   #              ### | #                #
        //   ################## | ##################    +x
        // ---------------------0---------------------------
        //   ################## | ##################
        //   ###   Triangle   # | ###   Triangle   #
        //   #  ###    Split  # | #  ###    Split  #
        //   #     ###        # | #     ###        #
        //   #        ###     # | #        ###     #
        //   #           ###  # | #           ###  #
        //   #              ### | #              ###
        //   ################## | ##################
        //                      |

        // Quads are reformed by 2 triangles.
        public int DoubleSidedTriangleCount { get; private set; }

        public List<Vector3> VertexPositions { get; } = new List<Vector3>(); // one for each vertex
        public List<Vector2> VertexEditorUVs { get; } = new List<Vector2>(); // one for each vertex (ushort to save (GPU) memory and bandwidth)
        public List<Vector3> VertexColors { get; } = new List<Vector3>(); // one for each vertex

        public List<TextureArea> TriangleTextureAreas { get; } = new List<TextureArea>(); // one for each triangle
        public List<SectorFaceIdentity> TriangleSectorInfo { get; } = new List<SectorFaceIdentity>(); // one for each triangle

        public Dictionary<Vector3, List<int>> SharedVertices { get; } = new Dictionary<Vector3, List<int>>();
        public SortedList<SectorFaceIdentity, VertexRange> VertexRangeLookup { get; } = new SortedList<SectorFaceIdentity, VertexRange>();

        /// <summary>
        /// Gets a number that changes each time <see cref="Build"/> rebuilds the geometry or <see cref="UpdateFaceTexture"/> changes the texture of a face,
        /// so a cache of what was read from the geometry can tell that it is stale. Relighting changes only the vertex colors and keeps it.
        /// </summary>
        public int Version { get; private set; }

        /// <summary>
        /// Gets the number of times that <see cref="Build"/> has rebuilt the geometry, so a cache of the shapes of the faces can tell that it is stale. A new texture keeps it.
        /// </summary>
        internal int BuildCount { get; private set; }

        // useLegacyCode is used for converting legacy .PRJ files to .PRJ2 files
        public void Build(Room room, bool useLegacyCode = false)
        {
            Version++;
            BuildCount++;
            ClearGeometryData();

            int xMax = room.NumXSectors - 1;
            int zMax = room.NumZSectors - 1;
            Sector[,] sectors = room.Sectors;

            // Build face polygons
            for (int x = 0; x <= xMax; x++) // Outer X loop order matches VertexRangeKey sorting.
            {
                for (int z = 0; z <= zMax; z++)
                {
                    if (IsCornerSector(x, z, xMax, zMax))
                        continue;

                    Sector sector = sectors[x, z];

                    // Inner vertical faces for each cardinal direction
                    TryAddInnerVerticalFace(room, sectors, x, z, xMax, zMax, FaceDirection.PositiveZ, useLegacyCode);
                    TryAddInnerVerticalFace(room, sectors, x, z, xMax, zMax, FaceDirection.NegativeZ, useLegacyCode);
                    TryAddInnerVerticalFace(room, sectors, x, z, xMax, zMax, FaceDirection.PositiveX, useLegacyCode);
                    TryAddInnerVerticalFace(room, sectors, x, z, xMax, zMax, FaceDirection.NegativeX, useLegacyCode);

                    // Diagonal floor/ceiling faces
                    TryAddDiagonalFaces(room, sector, x, z, useLegacyCode);

                    // Border wall faces for each cardinal direction
                    TryAddBorderWallFace(room, sectors, x, z, xMax, zMax, FaceDirection.PositiveZ, useLegacyCode);
                    TryAddBorderWallFace(room, sectors, x, z, xMax, zMax, FaceDirection.NegativeZ, useLegacyCode);
                    TryAddBorderWallFace(room, sectors, x, z, xMax, zMax, FaceDirection.PositiveX, useLegacyCode);
                    TryAddBorderWallFace(room, sectors, x, z, xMax, zMax, FaceDirection.NegativeX, useLegacyCode);

                    // Floor and ceiling polygons
                    AddFloorAndCeilingFaces(room, sector, x, z);
                }
            }

            GroupSharedVertices();

            // Build color array
            VertexColors.Resize(VertexPositions.Count, room.Properties.AmbientLight);
        }

        #region Build Helpers

        private void ClearGeometryData()
        {
            VertexPositions.Clear();
            VertexEditorUVs.Clear();
            VertexColors.Clear();
            TriangleTextureAreas.Clear();
            TriangleSectorInfo.Clear();
            SharedVertices.Clear();
            VertexRangeLookup.Clear();
            DoubleSidedTriangleCount = 0;
        }

        private static bool IsCornerSector(int x, int z, int xMax, int zMax)
            => (x == 0 || x == xMax) && (z == 0 || z == zMax);

        /// <summary>
        /// Tries to add vertical faces at an inner (non-border) sector for the given cardinal direction.
        /// Skips if the sector is out of bounds or if the neighbor completely blocks the face.
        /// </summary>
        private void TryAddInnerVerticalFace(Room room, Sector[,] sectors, int x, int z,
            int xMax, int zMax, FaceDirection direction, bool useLegacyCode)
        {
            if (!IsInBoundsForInnerFace(x, z, xMax, zMax, direction))
                return;

            var (nx, nz) = GetNeighborPosition(x, z, direction);

            if (IsNeighborBlockingFace(sectors[nx, nz], direction))
                return;

            bool hasMiddle = ShouldCurrentSectorHaveMiddle(sectors[x, z], direction);

            AddVerticalFaces(room, x, z, direction,
                hasFloorPart: true, hasCeilingPart: true, hasMiddlePart: hasMiddle, useLegacyCode);
        }

        /// <summary>
        /// Adds diagonal floor/ceiling vertical faces if the sector has a diagonal split.
        /// </summary>
        private void TryAddDiagonalFaces(Room room, Sector sector, int x, int z, bool useLegacyCode)
        {
            bool canCross = !useLegacyCode && !sector.IsAnyWall;

            if (canCross && sector.Floor.HasReverseWall(isFloor: true))
            {
                AddCrossingStepFaces(room, x, z, isFloor: true);
            }
            else if (sector.Floor.DiagonalSplit != DiagonalSplit.None)
            {
                bool isWall = sector.Type == SectorType.Wall;

                AddVerticalFaces(room, x, z, FaceDirection.DiagonalFloor,
                    hasFloorPart: true, hasCeilingPart: isWall, hasMiddlePart: isWall, useLegacyCode);
            }

            if (canCross && sector.Ceiling.HasReverseWall(isFloor: false))
            {
                AddCrossingStepFaces(room, x, z, isFloor: false);
            }
            else if (sector.Ceiling.DiagonalSplit != DiagonalSplit.None && sector.Type != SectorType.Wall)
            {
                AddVerticalFaces(room, x, z, FaceDirection.DiagonalCeiling,
                    hasFloorPart: false, hasCeilingPart: true, hasMiddlePart: false, useLegacyCode);
            }
        }

        private void AddCrossingStepFaces(Room room, int x, int z, bool isFloor)
        {
            SectorWallData wall = room.GetDiagonalWallData(x, z, isDiagonalCeiling: !isFloor, normalize: false);

            foreach (SectorFaceData face in CrossingStepWalls.GetFaces(wall, isFloor))
                AddFace(room, x, z, face);
        }

        /// <summary>
        /// Tries to add vertical faces at a border sector for the given cardinal direction.
        /// Border walls may require portal lookup to determine if the middle face is needed.
        /// </summary>
        private void TryAddBorderWallFace(Room room, Sector[,] sectors, int x, int z,
            int xMax, int zMax, FaceDirection direction, bool useLegacyCode)
        {
            if (!IsOnBorderForDirection(x, z, xMax, zMax, direction))
                return;

            var (innerX, innerZ) = GetInnerNeighborForBorder(x, z, xMax, zMax, direction);

            if (IsNeighborBlockingFace(sectors[innerX, innerZ], direction))
                return;

            bool hasMiddle = ShouldBorderWallHaveMiddle(room, sectors[x, z], x, z, direction);

            AddVerticalFaces(room, x, z, direction,
                hasFloorPart: true, hasCeilingPart: true, hasMiddlePart: hasMiddle, useLegacyCode);
        }

        /// <summary>
        /// Builds floor and ceiling face polygons for the given sector, including ceiling winding reversal.
        /// </summary>
        private void AddFloorAndCeilingFaces(Room room, Sector sector, int x, int z)
        {
            // Floor polygons
            Room.RoomConnectionInfo floorPortalInfo = room.GetFloorRoomConnectionInfo(new VectorInt2(x, z));

            BuildFloorOrCeilingFace(room, x, z, sector.Floor, SectorFace.Floor, SectorFace.Floor_Triangle2, floorPortalInfo.VisualType);

            // Ceiling polygons (vertices need reversed winding)
            int ceilingStartVertex = VertexPositions.Count;

            Room.RoomConnectionInfo ceilingPortalInfo = room.GetCeilingRoomConnectionInfo(new VectorInt2(x, z));

            BuildFloorOrCeilingFace(room, x, z, sector.Ceiling, SectorFace.Ceiling, SectorFace.Ceiling_Triangle2, ceilingPortalInfo.VisualType);

            ReverseCeilingWinding(ceilingStartVertex);
        }

        /// <summary>
        /// Reverses the winding order of ceiling triangles so they face downward.
        /// Swaps the first and third vertices of each triangle.
        /// </summary>
        private void ReverseCeilingWinding(int startVertex)
        {
            for (int i = startVertex; i < VertexPositions.Count; i += 3)
            {
                (VertexPositions[i], VertexPositions[i + 2]) = (VertexPositions[i + 2], VertexPositions[i]);
                (VertexEditorUVs[i], VertexEditorUVs[i + 2]) = (VertexEditorUVs[i + 2], VertexEditorUVs[i]);

                TextureArea textureArea = TriangleTextureAreas[i / 3];
                Swap.Do(ref textureArea.TexCoord0, ref textureArea.TexCoord2);
                TriangleTextureAreas[i / 3] = textureArea;
            }
        }

        private void GroupSharedVertices()
        {
            for (int i = 0; i < VertexPositions.Count; ++i)
            {
                Vector3 position = VertexPositions[i];

                if (!SharedVertices.TryGetValue(position, out var list))
                    SharedVertices.Add(position, list = new List<int>());

                list.Add(i);
            }
        }

        #endregion Build Helpers

        #region Direction & Geometry Helpers

        /// <summary>
        /// Returns the pair of diagonal splits that face toward the given direction.
        /// A wall sector with one of these splits (or <see cref="DiagonalSplit.None"/>) blocks faces from this direction.
        /// </summary>
        private static (DiagonalSplit Split1, DiagonalSplit Split2) GetBlockingDiagonalSplits(FaceDirection direction)
        {
            return direction switch
            {
                FaceDirection.PositiveZ => (DiagonalSplit.XpZn, DiagonalSplit.XnZn),
                FaceDirection.NegativeZ => (DiagonalSplit.XpZp, DiagonalSplit.XnZp),
                FaceDirection.PositiveX => (DiagonalSplit.XnZn, DiagonalSplit.XnZp),
                FaceDirection.NegativeX => (DiagonalSplit.XpZn, DiagonalSplit.XpZp),
                _ => throw new ArgumentException("Invalid cardinal direction.", nameof(direction))
            };
        }

        /// <summary>
        /// Checks whether a neighboring sector is a wall that completely blocks the face from the given direction.
        /// A wall blocks when it has no diagonal split, or its split faces into the given direction.
        /// </summary>
        private static bool IsNeighborBlockingFace(Sector neighbor, FaceDirection direction)
        {
            if (neighbor.Type != SectorType.Wall)
                return false;

            DiagonalSplit ds = neighbor.Floor.DiagonalSplit;

            if (ds == DiagonalSplit.None)
                return true;

            var (split1, split2) = GetBlockingDiagonalSplits(direction);

            return ds == split1 || ds == split2;
        }

        /// <summary>
        /// Determines if the current sector should have a middle wall part for the given direction.
        /// Middle parts appear on wall sectors and portals with textured faces, unless the sector's
        /// diagonal split faces the same direction (making a middle face unnecessary).
        /// </summary>
        private static bool ShouldCurrentSectorHaveMiddle(Sector sector, FaceDirection direction)
        {
            bool isWallOrTexturedPortal = sector.Type == SectorType.Wall
                || (sector.WallPortal?.HasTexturedFaces ?? false);

            if (!isWallOrTexturedPortal)
                return false;

            var (split1, split2) = GetBlockingDiagonalSplits(direction);
            DiagonalSplit ds = sector.Floor.DiagonalSplit;

            return ds != split1 && ds != split2;
        }

        /// <summary>
        /// Checks whether the sector at (x, z) is within valid bounds for an inner (non-border) vertical face
        /// in the given direction. The perpendicular axis must be in the inner range, and the along-axis
        /// must have room for a valid inner neighbor.
        /// </summary>
        private static bool IsInBoundsForInnerFace(int x, int z, int xMax, int zMax, FaceDirection direction)
        {
            return direction switch
            {
                FaceDirection.PositiveZ => x > 0 && x < xMax && z > 0 && z < zMax - 1,
                FaceDirection.NegativeZ => x > 0 && x < xMax && z > 1 && z < zMax,
                FaceDirection.PositiveX => z > 0 && z < zMax && x > 0 && x < xMax - 1,
                FaceDirection.NegativeX => z > 0 && z < zMax && x > 1 && x < xMax,
                _ => false
            };
        }

        private static (int X, int Z) GetNeighborPosition(int x, int z, FaceDirection direction)
        {
            return direction switch
            {
                FaceDirection.PositiveZ => (x, z + 1),
                FaceDirection.NegativeZ => (x, z - 1),
                FaceDirection.PositiveX => (x + 1, z),
                FaceDirection.NegativeX => (x - 1, z),
                _ => throw new ArgumentException("Invalid cardinal direction.", nameof(direction))
            };
        }

        private static FaceDirection GetOppositeDirection(FaceDirection direction)
        {
            return direction switch
            {
                FaceDirection.PositiveZ => FaceDirection.NegativeZ,
                FaceDirection.NegativeZ => FaceDirection.PositiveZ,
                FaceDirection.PositiveX => FaceDirection.NegativeX,
                FaceDirection.NegativeX => FaceDirection.PositiveX,
                _ => throw new ArgumentException("Invalid cardinal direction.", nameof(direction))
            };
        }

        /// <summary>
        /// Checks whether (x, z) is on the room border that corresponds to the given face direction.
        /// Border at z=0 faces +Z (inward), border at x=0 faces +X (inward), etc.
        /// </summary>
        private static bool IsOnBorderForDirection(int x, int z, int xMax, int zMax, FaceDirection direction)
        {
            return direction switch
            {
                FaceDirection.PositiveZ => z == 0 && x > 0 && x < xMax,
                FaceDirection.NegativeZ => z == zMax && x > 0 && x < xMax,
                FaceDirection.PositiveX => x == 0 && z > 0 && z < zMax,
                FaceDirection.NegativeX => x == xMax && z > 0 && z < zMax,
                _ => false
            };
        }

        /// <summary>
        /// Gets the position of the first inner (non-border) sector adjacent to the border
        /// in the given direction. For +Z border (z=0), this is (x, 1), etc.
        /// </summary>
        private static (int X, int Z) GetInnerNeighborForBorder(int x, int z, int xMax, int zMax, FaceDirection direction)
        {
            return direction switch
            {
                FaceDirection.PositiveZ => (x, 1),
                FaceDirection.NegativeZ => (x, zMax - 1),
                FaceDirection.PositiveX => (1, z),
                FaceDirection.NegativeX => (xMax - 1, z),
                _ => throw new ArgumentException("Invalid cardinal direction.", nameof(direction))
            };
        }

        /// <summary>
        /// Determines if a border wall should have a middle face, considering:
        /// 1. Border walls without portals always have middle faces.
        /// 2. Portals with textured faces show the middle.
        /// 3. Portals where the adjoining room's facing sector is a blocking wall.
        /// </summary>
        private static bool ShouldBorderWallHaveMiddle(Room room, Sector sector, int x, int z, FaceDirection direction)
        {
            if (sector.Type == SectorType.BorderWall && sector.WallPortal is null)
                return true;

            if (sector.WallPortal?.HasTexturedFaces ?? false)
                return true;

            if (sector.WallPortal is not null)
            {
                Room adjoiningRoom = ResolveAdjoiningRoom(room, sector.WallPortal);
                Sector facingSector = GetAdjoiningFacingSector(room, adjoiningRoom, x, z, direction);
                return IsNeighborBlockingFace(facingSector, GetOppositeDirection(direction));
            }

            return false;
        }

        /// <summary>
        /// Resolves the actual adjoining room, accounting for alternated (flipped) room pairs.
        /// </summary>
        private static Room ResolveAdjoiningRoom(Room room, PortalInstance portal)
        {
            Room adjoiningRoom = portal.AdjoiningRoom;

            if (room.Alternated && room.AlternateBaseRoom is not null &&
                adjoiningRoom.Alternated && adjoiningRoom.AlternateRoom is not null)
            {
                adjoiningRoom = adjoiningRoom.AlternateRoom;
            }

            return adjoiningRoom;
        }

        /// <summary>
        /// Gets the sector in the adjoining room that faces back toward our room's border sector.
        /// The facing sector is at the opposite border edge of the adjoining room.
        /// </summary>
        private static Sector GetAdjoiningFacingSector(Room room, Room adjoiningRoom, int x, int z, FaceDirection direction)
        {
            int facingX = x + (room.Position.X - adjoiningRoom.Position.X);
            int facingZ = z + (room.Position.Z - adjoiningRoom.Position.Z);

            return direction switch
            {
                FaceDirection.PositiveZ => adjoiningRoom.GetSectorTry(facingX, adjoiningRoom.NumZSectors - 2) ?? Sector.Empty,
                FaceDirection.NegativeZ => adjoiningRoom.GetSectorTry(facingX, 1) ?? Sector.Empty,
                FaceDirection.PositiveX => adjoiningRoom.GetSectorTry(adjoiningRoom.NumXSectors - 2, facingZ) ?? Sector.Empty,
                FaceDirection.NegativeX => adjoiningRoom.GetSectorTry(1, facingZ) ?? Sector.Empty,
                _ => throw new ArgumentException("Invalid cardinal direction.", nameof(direction))
            };
        }

        #endregion Direction & Geometry Helpers

        /// <summary>
        /// Gets which diagonal of the sector a triangle of a floor or a ceiling is cut along. It is that of the surface
        /// (<see cref="SectorSurface.SplitDirectionIsXEqualsZWithDiagonalSplit"/>), except beside a triangular portal in a surface that does not fold: the portal has its own there.
        /// </summary>
        /// <param name="x">The sector on X.</param>
        /// <param name="z">The sector on Z.</param>
        /// <param name="face">The face of the floor or the ceiling.</param>
        /// <returns>
        /// <see langword="true"/> for the diagonal from the corner of the lower X and Z to that of the higher X and Z, <see langword="false"/> for the other one, or <see langword="null"/> when the
        /// face is not drawn as a triangle.
        /// </returns>
        public bool? IsCutAlongXEqualsZ(int x, int z, SectorFace face)
        {
            if (!VertexRangeLookup.TryGetValue(new SectorFaceIdentity(x, z, face), out VertexRange range) || range.Count != 3)
                return null;

            float middleX = (x + 0.5f) * Level.SectorSizeUnit;
            float middleZ = (z + 0.5f) * Level.SectorSizeUnit;
            int cornersOnDiagonal = 0;

            for (int i = range.Start; i < range.Start + range.Count; i++)
            {
                if (VertexPositions[i].X > middleX == VertexPositions[i].Z > middleZ)
                    cornersOnDiagonal++;
            }

            return cornersOnDiagonal == 2;
        }

        public void UpdateFaceTexture(int x, int z, SectorFace face, TextureArea texture, bool wasDoubleSided)
        {
            Version++;

            VertexRange range = VertexRangeLookup.GetValueOrDefault(new SectorFaceIdentity(x, z, face));

            if (range.Count == 3) // Triangle
            {
                if (wasDoubleSided)
                    DoubleSidedTriangleCount--;

                if (texture.DoubleSided)
                    DoubleSidedTriangleCount++;

                if (face is SectorFace.Ceiling or SectorFace.Ceiling_Triangle2)
                    Swap.Do(ref texture.TexCoord0, ref texture.TexCoord2);

                TriangleTextureAreas[range.Start / 3] = texture;
            }
            else if (range.Count == 6) // Quad
            {
                if (wasDoubleSided)
                    DoubleSidedTriangleCount -= 2;

                if (texture.DoubleSided)
                    DoubleSidedTriangleCount += 2;

                TextureArea texture0 = texture;
                texture0.TexCoord0 = texture.TexCoord2;
                texture0.TexCoord1 = texture.TexCoord3;
                texture0.TexCoord2 = texture.TexCoord1;

                if (face is SectorFace.Ceiling or SectorFace.Ceiling_Triangle2)
                    Swap.Do(ref texture0.TexCoord0, ref texture0.TexCoord2);

                TriangleTextureAreas[range.Start / 3] = texture0;

                TextureArea texture1 = texture;
                texture1.TexCoord0 = texture.TexCoord0;
                texture1.TexCoord1 = texture.TexCoord1;
                texture1.TexCoord2 = texture.TexCoord3;

                if (face is SectorFace.Ceiling or SectorFace.Ceiling_Triangle2)
                    Swap.Do(ref texture1.TexCoord0, ref texture1.TexCoord2);

                TriangleTextureAreas[(range.Start + 3) / 3] = texture1;
            }
        }

        private enum FaceDirection
        {
            PositiveZ, NegativeZ, PositiveX, NegativeX, DiagonalFloor, DiagonalCeiling, DiagonalWall
        }

        private void BuildFloorOrCeilingFace(Room room, int x, int z, SectorSurface surface,
            SectorFace face1, SectorFace face2, Room.RoomConnectionType portalMode)
        {
            Sector sector = room.Sectors[x, z];
            DiagonalSplit splitType = surface.DiagonalSplit;
            int h0 = surface.XnZp, h1 = surface.XpZp, h2 = surface.XpZn, h3 = surface.XnZn;

            if (!ShouldBuildHorizontalFace(sector.Type, splitType, portalMode))
                return;

            // Adjust split direction based on triangular portal orientation
            bool diagonalSplitXEqualsY = AdjustSplitDirectionForPortal(h0, h1, h2, h3, surface.SplitDirectionIsXEqualsZ, portalMode);

            // Apply default textures if needed
            ApplyDefaultTextureIfNone(sector, face1, room.Level.Settings.DefaultTexture);
            ApplyDefaultTextureIfNone(sector, face2, room.Level.Settings.DefaultTexture);

            TextureArea face1Texture = sector.GetFaceTexture(face1);
            TextureArea face2Texture = sector.GetFaceTexture(face2);

            // Precompute corner world-space coordinates
            //
            // XnZp(h0) --- XpZp(h1)
            //    |     \ /     |
            // XnZn(h3) --- XpZn(h2)
            //
            float xBase = x * Level.SectorSizeUnit;
            float xNext = (x + 1) * Level.SectorSizeUnit;
            float zBase = z * Level.SectorSizeUnit;
            float zNext = (z + 1) * Level.SectorSizeUnit;

            if (splitType != DiagonalSplit.None)
            {
                BuildDiagonalSplitFace(x, z, sector.Type, surface, portalMode,
                    face1, face2, face1Texture, face2Texture,
                    xBase, xNext, zBase, zNext);
            }
            else if (SectorSurface.IsQuad2(h0, h1, h2, h3) && portalMode == Room.RoomConnectionType.NoPortal)
            {
                // Flat quad - no triangle split needed
                AddQuad(x, z, face1,
                    new Vector3(xBase, h0, zNext), new Vector3(xNext, h1, zNext),
                    new Vector3(xNext, h2, zBase), new Vector3(xBase, h3, zBase),
                    face1Texture,
                    new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
            }
            else
            {
                // Non-flat quad: split into 2 triangles
                BuildSplitQuadFace(x, z, portalMode, diagonalSplitXEqualsY,
                    face1, face2, face1Texture, face2Texture,
                    xBase, xNext, zBase, zNext, h0, h1, h2, h3);
            }
        }

        private static bool ShouldBuildHorizontalFace(SectorType sectorType, DiagonalSplit splitType, Room.RoomConnectionType portalMode)
        {
            if (portalMode == Room.RoomConnectionType.FullPortal)
                return false;

            if (sectorType == SectorType.BorderWall)
                return false;

            if (sectorType == SectorType.Wall && splitType == DiagonalSplit.None)
                return false;

            return true;
        }

        private static bool AdjustSplitDirectionForPortal(int h0, int h1, int h2, int h3,
            bool splitXEqualsY, Room.RoomConnectionType portalMode)
        {
            if (!SectorSurface.IsQuad2(h0, h1, h2, h3))
                return splitXEqualsY;

            return portalMode switch
            {
                Room.RoomConnectionType.TriangularPortalXnZp or
                Room.RoomConnectionType.TriangularPortalXpZn => true,

                Room.RoomConnectionType.TriangularPortalXpZp or
                Room.RoomConnectionType.TriangularPortalXnZn => false,

                _ => splitXEqualsY
            };
        }

        private static void ApplyDefaultTextureIfNone(Sector sector, SectorFace face, TextureArea defaultTexture)
        {
            if (defaultTexture != TextureArea.None && sector.GetFaceTexture(face) == TextureArea.None)
                sector.SetFaceTexture(face, defaultTexture);
        }

        /// <summary>
        /// Builds triangles for a diagonally split floor/ceiling sector: the main half at the stored corners and the step half at its own heights
        /// (<see cref="SectorSurface.GetHeight(SectorEdge, SurfaceHalf)"/>), which are the apex at all three corners while it is not detached. The main half
        /// of a diagonal wall is the wall and is not built.
        /// </summary>
        private void BuildDiagonalSplitFace(int x, int z, SectorType sectorType, SectorSurface surface,
            Room.RoomConnectionType portalMode, SectorFace face1, SectorFace face2,
            TextureArea face1Texture, TextureArea face2Texture,
            float xBase, float xNext, float zBase, float zNext)
        {
            bool isWall = sectorType == SectorType.Wall;

            int h0 = surface.XnZp, h1 = surface.XpZp, h2 = surface.XpZn, h3 = surface.XnZn;

            int step0 = surface.GetHeight(SectorEdge.XnZp, SurfaceHalf.Step),
                step1 = surface.GetHeight(SectorEdge.XpZp, SurfaceHalf.Step),
                step2 = surface.GetHeight(SectorEdge.XpZn, SurfaceHalf.Step),
                step3 = surface.GetHeight(SectorEdge.XnZn, SurfaceHalf.Step);

            switch (surface.DiagonalSplit)
            {
                case DiagonalSplit.XpZn:
                    // Step half (face1): apex XnZp
                    if (portalMode != Room.RoomConnectionType.TriangularPortalXnZp)
                    {
                        AddTriangle(x, z, face1,
                            new Vector3(xBase, step3, zBase), new Vector3(xBase, step0, zNext), new Vector3(xNext, step1, zNext),
                            face1Texture, new Vector2(0, 1), new Vector2(0, 0), new Vector2(1, 0), isXEqualYDiagonal: true);
                    }

                    // Main half (face2)
                    if (portalMode != Room.RoomConnectionType.TriangularPortalXpZn && !isWall)
                    {
                        AddTriangle(x, z, face2,
                            new Vector3(xNext, h1, zNext), new Vector3(xNext, h2, zBase), new Vector3(xBase, h3, zBase),
                            face2Texture, new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1), isXEqualYDiagonal: true);
                    }

                    break;

                case DiagonalSplit.XnZn:
                    // Step half (face1): apex XpZp
                    if (portalMode != Room.RoomConnectionType.TriangularPortalXpZp)
                    {
                        AddTriangle(x, z, face1,
                            new Vector3(xBase, step0, zNext), new Vector3(xNext, step1, zNext), new Vector3(xNext, step2, zBase),
                            face1Texture, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), isXEqualYDiagonal: false);
                    }

                    // Main half (face2)
                    if (portalMode != Room.RoomConnectionType.TriangularPortalXnZn && !isWall)
                    {
                        AddTriangle(x, z, face2,
                            new Vector3(xNext, h2, zBase), new Vector3(xBase, h3, zBase), new Vector3(xBase, h0, zNext),
                            face2Texture, new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, 0), isXEqualYDiagonal: false);
                    }

                    break;

                case DiagonalSplit.XnZp:
                    // Step half (face2): apex XpZn
                    if (portalMode != Room.RoomConnectionType.TriangularPortalXpZn)
                    {
                        AddTriangle(x, z, face2,
                            new Vector3(xNext, step1, zNext), new Vector3(xNext, step2, zBase), new Vector3(xBase, step3, zBase),
                            face2Texture, new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1), isXEqualYDiagonal: true);
                    }

                    // Main half (face1)
                    if (portalMode != Room.RoomConnectionType.TriangularPortalXnZp && !isWall)
                    {
                        AddTriangle(x, z, face1,
                            new Vector3(xBase, h3, zBase), new Vector3(xBase, h0, zNext), new Vector3(xNext, h1, zNext),
                            face1Texture, new Vector2(0, 1), new Vector2(0, 0), new Vector2(1, 0), isXEqualYDiagonal: true);
                    }

                    break;

                case DiagonalSplit.XpZp:
                    // Step half (face2): apex XnZn
                    if (portalMode != Room.RoomConnectionType.TriangularPortalXnZn)
                    {
                        AddTriangle(x, z, face2,
                            new Vector3(xNext, step2, zBase), new Vector3(xBase, step3, zBase), new Vector3(xBase, step0, zNext),
                            face2Texture, new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, 0), isXEqualYDiagonal: false);
                    }

                    // Main half (face1)
                    if (portalMode != Room.RoomConnectionType.TriangularPortalXpZp && !isWall)
                    {
                        AddTriangle(x, z, face1,
                            new Vector3(xBase, h0, zNext), new Vector3(xNext, h1, zNext), new Vector3(xNext, h2, zBase),
                            face1Texture, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), isXEqualYDiagonal: false);
                    }

                    break;

                default:
                    throw new NotSupportedException("Unknown DiagonalSplit type.");
            }
        }

        /// <summary>
        /// Builds two triangles for a non-flat quad face (no diagonal wall split).
        /// The split direction determines if the diagonal goes along X=Z or X=-Z.
        /// </summary>
        private void BuildSplitQuadFace(int x, int z, Room.RoomConnectionType portalMode, bool splitXEqualsY,
            SectorFace face1, SectorFace face2, TextureArea face1Texture, TextureArea face2Texture,
            float xBase, float xNext, float zBase, float zNext,
            int h0, int h1, int h2, int h3)
        {
            Vector3 pXnZp = new(xBase, h0, zNext);
            Vector3 pXpZp = new(xNext, h1, zNext);
            Vector3 pXpZn = new(xNext, h2, zBase);
            Vector3 pXnZn = new(xBase, h3, zBase);

            if (splitXEqualsY
                || portalMode == Room.RoomConnectionType.TriangularPortalXnZp
                || portalMode == Room.RoomConnectionType.TriangularPortalXpZn)
            {
                // Split along XnZn-XpZp diagonal (X = Z direction)
                if (portalMode != Room.RoomConnectionType.TriangularPortalXnZp)
                {
                    AddTriangle(x, z, face2, pXnZn, pXnZp, pXpZp,
                        face2Texture, new Vector2(0, 1), new Vector2(0, 0), new Vector2(1, 0),
                        isXEqualYDiagonal: true);
                }

                if (portalMode != Room.RoomConnectionType.TriangularPortalXpZn)
                {
                    AddTriangle(x, z, face1, pXpZp, pXpZn, pXnZn,
                        face1Texture, new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1),
                        isXEqualYDiagonal: true);
                }
            }
            else
            {
                // Split along XnZp-XpZn diagonal (X = -Z direction)
                if (portalMode != Room.RoomConnectionType.TriangularPortalXpZp)
                {
                    AddTriangle(x, z, face1, pXnZp, pXpZp, pXpZn,
                        face1Texture, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1),
                        isXEqualYDiagonal: false);
                }

                if (portalMode != Room.RoomConnectionType.TriangularPortalXnZn)
                {
                    AddTriangle(x, z, face2, pXpZn, pXnZn, pXnZp,
                        face2Texture, new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, 0),
                        isXEqualYDiagonal: false);
                }
            }
        }

        /// <summary>
        /// Builds and adds vertical wall face polygons (floor part, ceiling part, and/or middle part)
        /// for a single sector edge in the given <paramref name="faceDirection"/>.
        /// <para>
        /// The wall data is retrieved from the room based on the direction, then each requested
        /// wall section (floor, ceiling, middle) is decomposed into triangles/quads and appended
        /// to the geometry buffers via <see cref="AddFace"/>.
        /// </para>
        /// </summary>
        /// <param name="room">The room containing the sector.</param>
        /// <param name="x">Sector X coordinate.</param>
        /// <param name="z">Sector Z coordinate.</param>
        /// <param name="faceDirection">The wall direction (cardinal or diagonal).</param>
        /// <param name="hasFloorPart">Whether to generate the floor portion of the wall (QA + extra floor splits).</param>
        /// <param name="hasCeilingPart">Whether to generate the ceiling portion of the wall (WS + extra ceiling splits).</param>
        /// <param name="hasMiddlePart">Whether to generate the middle wall face between floor and ceiling portions.</param>
        /// <param name="useLegacyCode">When <see langword="true"/>, uses legacy PRJ wall geometry logic
        /// and skips wall data normalization.</param>
        private void AddVerticalFaces(Room room, int x, int z, FaceDirection faceDirection,
            bool hasFloorPart, bool hasCeilingPart, bool hasMiddlePart, bool useLegacyCode = false)
        {
            bool normalize = !useLegacyCode;

            SectorWallData wallData = faceDirection switch
            {
                FaceDirection.PositiveZ => room.GetWallData(x, z, Direction.PositiveZ, normalize),
                FaceDirection.NegativeZ => room.GetWallData(x, z, Direction.NegativeZ, normalize),
                FaceDirection.PositiveX => room.GetWallData(x, z, Direction.PositiveX, normalize),
                FaceDirection.NegativeX => room.GetWallData(x, z, Direction.NegativeX, normalize),
                FaceDirection.DiagonalFloor => room.GetDiagonalWallData(x, z, isDiagonalCeiling: false, normalize),
                FaceDirection.DiagonalCeiling => room.GetDiagonalWallData(x, z, isDiagonalCeiling: true, normalize),
                _ => throw new NotSupportedException($"Face direction '{faceDirection}' is not supported for vertical faces.")
            };

            Sector sector = room.Sectors[x, z];

            if (hasFloorPart)
            {
                IReadOnlyList<SectorFaceData> floorFaces = useLegacyCode
                    ? LegacyWallGeometry.GetVerticalFloorPartFaces(wallData, sector.IsAnyWall)
                    : wallData.GetVerticalFloorPartFaces(sector.Floor.DiagonalSplit);

                for (int i = 0; i < floorFaces.Count; i++)
                    AddFace(room, x, z, floorFaces[i]);
            }

            if (hasCeilingPart)
            {
                IReadOnlyList<SectorFaceData> ceilingFaces = useLegacyCode
                    ? LegacyWallGeometry.GetVerticalCeilingPartFaces(wallData, sector.IsAnyWall)
                    : wallData.GetVerticalCeilingPartFaces(sector.Ceiling.DiagonalSplit);

                for (int i = 0; i < ceilingFaces.Count; i++)
                    AddFace(room, x, z, ceilingFaces[i]);
            }

            if (hasMiddlePart)
            {
                SectorFaceData? middleFace = useLegacyCode
                    ? LegacyWallGeometry.GetVerticalMiddlePartFace(wallData)
                    : wallData.GetVerticalMiddleFace();

                if (middleFace.HasValue)
                    AddFace(room, x, z, middleFace.Value);
            }
        }

        /// <summary>
        /// Adds a single vertical wall face (triangle or quad) to the geometry buffers.
        /// Applies the default texture if the face has no texture assigned.
        /// </summary>
        private void AddFace(Room room, int x, int z, SectorFaceData face)
        {
            Sector sector = room.Sectors[x, z];

            bool shouldApplyDefaultTexture = sector.GetFaceTexture(face.Face) == TextureArea.None
                && room.Level.Settings.DefaultTexture != TextureArea.None;

            if (shouldApplyDefaultTexture)
                sector.SetFaceTexture(face.Face, room.Level.Settings.DefaultTexture);

            TextureArea texture = sector.GetFaceTexture(face.Face);

            if (face.IsQuad && face.P3 is { } p3 && face.UV3 is { } uv3)
                AddQuad(x, z, face.Face, face.P0, face.P1, face.P2, p3, texture, face.UV0, face.UV1, face.UV2, uv3);
            else if (face.IsXEqualYDiagonal is { } diagonal)
                AddTriangle(x, z, face.Face, face.P0, face.P1, face.P2, texture, face.UV0, face.UV1, face.UV2, diagonal);
            else
                throw new InvalidOperationException("Incomplete sector face geometry.");
        }

        private void AddQuad(int x, int z, SectorFace face, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
                             TextureArea texture, Vector2 editorUV0, Vector2 editorUV1, Vector2 editorUV2, Vector2 editorUV3)
        {
            if (texture.DoubleSided)
                DoubleSidedTriangleCount += 2;

            VertexRangeLookup.Add(new SectorFaceIdentity(x, z, face), new VertexRange(VertexPositions.Count, 6));

            VertexPositions.Add(p1);
            VertexPositions.Add(p2);
            VertexPositions.Add(p0);
            VertexPositions.Add(p3);
            VertexPositions.Add(p0);
            VertexPositions.Add(p2);

            VertexEditorUVs.Add(editorUV1);
            VertexEditorUVs.Add(editorUV2);
            VertexEditorUVs.Add(editorUV0);
            VertexEditorUVs.Add(editorUV3);
            VertexEditorUVs.Add(editorUV0);
            VertexEditorUVs.Add(editorUV2);

            TextureArea texture0 = texture;
            texture0.TexCoord0 = texture.TexCoord2;
            texture0.TexCoord1 = texture.TexCoord3;
            texture0.TexCoord2 = texture.TexCoord1;
            TriangleTextureAreas.Add(texture0);
            TriangleSectorInfo.Add(new SectorFaceIdentity(x, z, face));

            TextureArea texture1 = texture;
            texture1.TexCoord0 = texture.TexCoord0;
            texture1.TexCoord1 = texture.TexCoord1;
            texture1.TexCoord2 = texture.TexCoord3;
            TriangleTextureAreas.Add(texture1);
            TriangleSectorInfo.Add(new SectorFaceIdentity(x, z, face));
        }

        private void AddTriangle(int x, int z, SectorFace face, Vector3 p0, Vector3 p1, Vector3 p2, TextureArea texture, Vector2 editorUV0, Vector2 editorUV1, Vector2 editorUV2, bool isXEqualYDiagonal)
        {
            if (texture.DoubleSided)
                DoubleSidedTriangleCount++;

            var editorUvFactor = new Vector2(isXEqualYDiagonal ? -1.0f : 1.0f, -1.0f);
            VertexRangeLookup.Add(new SectorFaceIdentity(x, z, face), new VertexRange(VertexPositions.Count, 3));

            VertexPositions.Add(p0);
            VertexPositions.Add(p1);
            VertexPositions.Add(p2);

            VertexEditorUVs.Add(editorUV0 * editorUvFactor);
            VertexEditorUVs.Add(editorUV1 * editorUvFactor);
            VertexEditorUVs.Add(editorUV2 * editorUvFactor);

            TriangleTextureAreas.Add(texture);
            TriangleSectorInfo.Add(new SectorFaceIdentity(x, z, face));
        }
    }

    public struct VertexRange
    {
        public int Start;
        public int Count;

        public VertexRange(int start, int count)
        {
            Start = start;
            Count = count;
        }
    }
}
