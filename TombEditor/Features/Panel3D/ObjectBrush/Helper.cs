#nullable enable

using Keys = TombLib.Input.EditorKey;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF.Input;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.Panel3D.ObjectBrush
{
    /// <summary>What the object brush does to the open level at one point of a stroke: it places, picks and selects objects.</summary>
    /// <param name="session">The session of the level.</param>
    /// <param name="selection">The selection of the user.</param>
    /// <param name="modes">The mode, the tool and the action of the editor.</param>
    /// <param name="picks">What the user picked: the items that the brush places.</param>
    /// <param name="settings">The settings of the editor.</param>
    /// <param name="document">Announces the objects.</param>
    /// <param name="lighting">The lighting of the level.</param>
    /// <param name="objects">Adds objects to the selection and takes them out.</param>
    /// <param name="random">Where the objects come and how they are turned and scaled.</param>
    internal sealed class Helpers(
        LevelSession session,
        ISelectionService selection,
        IModeService modes,
        IPickService picks,
        ISettings settings,
        ILevelDocument document,
        ILevelLighting lighting,
        ObjectSelectionCommands objects,
        Random random)
    {
        // Direction angle for FollowMouseDirection mode. Set by Panel3D before each stroke call.
        internal float? MouseDirectionAngle { get; set; }

        // The values of the brush as the settings hold them now.
        private ObjectBrushSettings Brush()
            => ObjectBrushSettings.Read(settings);

        #region Floor Height and Geometry Queries

        public static float? GetFloorHeightAtPoint(Room room, float localX, float localZ)
        {
            float sectorX = localX / Level.SectorSizeUnit;
            float sectorZ = localZ / Level.SectorSizeUnit;

            int ix = (int)sectorX;
            int iz = (int)sectorZ;

            var sector = room.GetSectorTry(new VectorInt2(ix, iz));
            if (sector == null || sector.IsAnyWall)
                return null;

            float fx = sectorX - ix;
            float fz = sectorZ - iz;

            float h00 = sector.Floor.XnZn;
            float h10 = sector.Floor.XpZn;
            float h01 = sector.Floor.XnZp;
            float h11 = sector.Floor.XpZp;

            float height = h00 * (1 - fx) * (1 - fz) +
                           h10 * fx * (1 - fz) +
                           h01 * (1 - fx) * fz +
                           h11 * fx * fz;

            return height;
        }

        public static bool IsValidFloorPosition(Room room, int sectorX, int sectorZ)
        {
            if (sectorX < 1 || sectorZ < 1 || sectorX >= room.NumXSectors - 1 || sectorZ >= room.NumZSectors - 1)
                return false;

            var sector = room.GetSectorTry(new VectorInt2(sectorX, sectorZ));
            return sector != null && !sector.IsAnyWall;
        }

        public static bool IsWithinConstraint(int sectorX, int sectorZ, SectorRegion? constraint)
            => constraint is not { } region || region.Contains(sectorX, sectorZ);

        // The selected sectors of a room, in the coordinates of a room that the brush reaches from there.
        private static SectorRegion? MoveConstraint(SectorRegion? constraint, Room from, Room to)
            => constraint?.Translate(from.SectorPos - to.SectorPos);

        public static (Room Room, float LocalX, float LocalZ) ResolveFloorRoom(Room room, float localX, float localZ)
        {
            int sectorX = (int)(localX / Level.SectorSizeUnit);
            int sectorZ = (int)(localZ / Level.SectorSizeUnit);

            var sector = room.GetSectorTry(new VectorInt2(sectorX, sectorZ));

            if (sector?.FloorPortal != null)
            {
                // Only probe through solid collisional portals.
                var connInfo = room.GetFloorRoomConnectionInfo(new VectorInt2(sectorX, sectorZ), true);
                if (!sector.FloorPortal.IsTraversable || connInfo.TraversableType != Room.RoomConnectionType.FullPortal)
                    return (room, localX, localZ);

                var bottomRoom = sector.FloorPortal.AdjoiningRoom;
                if (bottomRoom != null)
                {
                    float bottomLocalX = localX + (room.WorldPos.X - bottomRoom.WorldPos.X);
                    float bottomLocalZ = localZ + (room.WorldPos.Z - bottomRoom.WorldPos.Z);

                    int bsx = (int)(bottomLocalX / Level.SectorSizeUnit);
                    int bsz = (int)(bottomLocalZ / Level.SectorSizeUnit);

                    if (IsValidFloorPosition(bottomRoom, bsx, bsz))
                        return (bottomRoom, bottomLocalX, bottomLocalZ);
                }
            }

            return (room, localX, localZ);
        }

        // Check if a position sits on a vertical non-solid non-collisional portal.
        public static bool IsOnNonSolidPortal(Room room, float localX, float localZ)
        {
            int sectorX = (int)(localX / Level.SectorSizeUnit);
            int sectorZ = (int)(localZ / Level.SectorSizeUnit);

            var sector = room.GetSectorTry(new VectorInt2(sectorX, sectorZ));
            if (sector?.FloorPortal == null)
                return false;

            var connInfo = room.GetFloorRoomConnectionInfo(new VectorInt2(sectorX, sectorZ), true);
            return connInfo.TraversableType != Room.RoomConnectionType.NoPortal &&
                   connInfo.TraversableType != Room.RoomConnectionType.FullPortal;
        }

        #endregion

        #region Bounding Box and Placement Safety

        public static BoundingBox? GetItemBoundingBox(Level level, IWadObject? wadObject)
        {
            if (wadObject is WadStatic wadStatic)
            {
                if (wadStatic.Mesh?.BoundingBox.Size.Length() > 0.0f)
                    return wadStatic.CollisionBox;
            }
            else if (wadObject is WadMoveable wadMoveable)
            {
                if (wadMoveable.Animations?.Count > 0 && wadMoveable.Animations[0].KeyFrames.Count > 0)
                    return wadMoveable.Animations[0].KeyFrames[0].BoundingBox;
            }
            else if (wadObject is ImportedGeometry geo)
            {
                if (geo.LoadedModel != null)
                {
                    // HACK: Invert Y axis of the bounding box.
                    var result = geo.LoadedModel.BoundingBox;
                    var min = result.Maximum.Y;
                    result.Maximum.Y = result.Minimum.Y;
                    result.Minimum.Y = min;

                    return result;
                }
            }

            return null;
        }

        // Checks if a room object instance matches one of the chosen IWadObject entries.
        private static bool MatchesChosen(ObjectInstance obj, IReadOnlyList<IWadObject> chosenItems)
        {
            if (obj is not PositionBasedObjectInstance pObj)
                return false;

            if (obj is ItemInstance item)
            {
                foreach (var chosen in chosenItems)
                {
                    if (chosen is WadMoveable m && !item.ItemType.IsStatic && item.ItemType.MoveableId == m.Id)
                        return true;
                    if (chosen is WadStatic s && item.ItemType.IsStatic && item.ItemType.StaticId == s.Id)
                        return true;
                }
            }
            else if (obj is ImportedGeometryInstance geoInst)
            {
                foreach (var chosen in chosenItems)
                {
                    if (chosen is ImportedGeometry geo && geoInst.Model == geo)
                        return true;
                }
            }

            return false;
        }

        // Checks bounding box corners at a given position and rotation for valid floor geometry.
        // Returns corrected Y position or null if any corner is over invalid geometry.

        public static float? GetSafePlacementHeight(Room room, Vector3 localPos, float rotationYDeg, float scale, BoundingBox bbox)
        {
            // Allow 1 unit of leeway to avoid precision issues with corners sitting exactly on sector boundaries.
            var scaledMin = new Vector2(bbox.Minimum.X * scale, bbox.Minimum.Z * scale) + Vector2.One;
            var scaledMax = new Vector2(bbox.Maximum.X * scale, bbox.Maximum.Z * scale) - Vector2.One;

            var corners = new Vector2[]
            {
                new Vector2(scaledMin.X, scaledMin.Y),
                new Vector2(scaledMax.X, scaledMin.Y),
                new Vector2(scaledMax.X, scaledMax.Y),
                new Vector2(scaledMin.X, scaledMax.Y)
            };

            float rotRad = rotationYDeg * (float)(Math.PI / 180.0);
            float cosR = (float)Math.Cos(rotRad);
            float sinR = (float)Math.Sin(rotRad);

            float minFloorHeight = float.MaxValue;

            // Place the object so the bottom of the bounding box rests on the lowest floor point.
            foreach (var corner in corners)
            {
                float rx = corner.X * cosR + corner.Y * sinR;
                float rz = -corner.X * sinR + corner.Y * cosR;

                float? floorH = GetFloorHeightAtPoint(room, localPos.X + rx, localPos.Z + rz);
                if (!floorH.HasValue)
                    return null;

                minFloorHeight = Math.Min(minFloorHeight, floorH.Value);
            }

            return minFloorHeight - bbox.Maximum.Y * scale;
        }

        #endregion

        #region Brush Area Queries

        public static List<Room> GetBrushRooms(Room currentRoom, bool includeAdjacent)
        {
            var rooms = new List<Room> { currentRoom };
            if (includeAdjacent)
            {
                foreach (var portal in currentRoom.Portals)
                {
                    if (portal.AdjoiningRoom == null || rooms.Contains(portal.AdjoiningRoom))
                        continue;

                    // Skip ceiling portals (room above) and non-traversable floor portals
                    // to match the traversability logic applied in ResolveFloorRoom.
                    if (portal.Direction == PortalDirection.Ceiling)
                        continue;
                    if (portal.Direction == PortalDirection.Floor && !portal.IsTraversable)
                        continue;

                    rooms.Add(portal.AdjoiningRoom);
                }
            }
            return rooms;
        }

        public static bool IsInBrushArea(float x, float z, float centerX, float centerZ, float radius, ObjectBrushShape shape)
        {
            float dx = x - centerX;
            float dz = z - centerZ;

            if (shape == ObjectBrushShape.Circle)
                return dx * dx + dz * dz <= radius * radius;
            else
                return Math.Abs(dx) <= radius && Math.Abs(dz) <= radius;
        }

        // Checks if an object's oriented bounding box (OBB) intersects the brush area.
        // Falls back to center-point test when no bounding box is available.
        private static bool DoesBoundingBoxIntersectBrush(float objX, float objZ, float rotY, float scale,
            BoundingBox? bbox, float centerX, float centerZ, float radius, ObjectBrushShape shape)
        {
            if (bbox == null || scale <= 0)
                return IsInBrushArea(objX, objZ, centerX, centerZ, radius, shape);

            var bb = bbox.Value;

            float cx = (bb.Minimum.X + bb.Maximum.X) * 0.5f * scale;
            float cz = (bb.Minimum.Z + bb.Maximum.Z) * 0.5f * scale;
            float hw = (bb.Maximum.X - bb.Minimum.X) * 0.5f * scale;
            float hd = (bb.Maximum.Z - bb.Minimum.Z) * 0.5f * scale;

            float r = rotY * (float)(Math.PI / 180.0);
            float c = (float)Math.Cos(r), s = (float)Math.Sin(r);

            float ocx = objX + cx * c + cz * s;
            float ocz = objZ - cx * s + cz * c;

            float dx = centerX - ocx, dz = centerZ - ocz;
            float lx = dx * c - dz * s, lz = dx * s + dz * c;

            if (shape == ObjectBrushShape.Circle)
            {
                float nx = Math.Max(-hw, Math.Min(hw, lx));
                float nz = Math.Max(-hd, Math.Min(hd, lz));
                float dx2 = lx - nx, dz2 = lz - nz;
                return dx2 * dx2 + dz2 * dz2 <= radius * radius;
            }

            float aw = hw * Math.Abs(c) + hd * Math.Abs(s);
            float ad = hw * Math.Abs(s) + hd * Math.Abs(c);

            return ocx - aw <= centerX + radius && ocx + aw >= centerX - radius &&
                   ocz - ad <= centerZ + radius && ocz + ad >= centerZ - radius;
        }

        private static int CountMatchingObjectsInArea(List<Vector2> positions, float centerWorldX, float centerWorldZ, float radius, ObjectBrushShape shape)
        {
            int count = 0;

            foreach (var pos in positions)
            {
                if (IsInBrushArea(pos.X, pos.Y, centerWorldX, centerWorldZ, radius, shape))
                    count++;
            }

            return count;
        }

        public static int GetTargetObjectCount(float radius, float density, ObjectBrushShape shape)
        {
            float radiusSectors = radius / Level.SectorSizeUnit;
            float area = shape == ObjectBrushShape.Circle ? (float)(Math.PI * radiusSectors * radiusSectors) : 2 * radiusSectors * (2 * radiusSectors);
            return Math.Max(1, (int)Math.Round(area * density));
        }

        #endregion

        #region Object Creation and Candidate Position Generation

        public static PositionBasedObjectInstance? CreateObjectInstance(IWadObject wadObject)
        {
            if (wadObject is WadStatic s)
                return new StaticInstance { WadObjectId = s.Id };
            else if (wadObject is WadMoveable m)
                return new MoveableInstance { WadObjectId = m.Id };
            else if (wadObject is ImportedGeometry geo)
                return new ImportedGeometryInstance { Model = geo };

            return null;
        }

        private List<Vector2> GenerateCandidatePositions(float centerWorldX, float centerWorldZ, float radius, float density, ObjectBrushShape shape)
        {
            var result = new List<Vector2>();

            if (density <= 0)
                return result;

            float cellSizeWorld = Level.SectorSizeUnit / (float)Math.Sqrt(density);

            int gridMinX = (int)Math.Floor((centerWorldX - radius) / cellSizeWorld);
            int gridMaxX = (int)Math.Ceiling((centerWorldX + radius) / cellSizeWorld);
            int gridMinZ = (int)Math.Floor((centerWorldZ - radius) / cellSizeWorld);
            int gridMaxZ = (int)Math.Ceiling((centerWorldZ + radius) / cellSizeWorld);

            for (int gx = gridMinX; gx <= gridMaxX; gx++)
            {
                for (int gz = gridMinZ; gz <= gridMaxZ; gz++)
                {
                    float px = (gx + (float)random.NextDouble()) * cellSizeWorld;
                    float pz = (gz + (float)random.NextDouble()) * cellSizeWorld;

                    if (IsInBrushArea(px, pz, centerWorldX, centerWorldZ, radius, shape))
                        result.Add(new Vector2(px, pz));
                }
            }

            return result;
        }

        #endregion

        #region Distance and Overlap Checks

        private static bool IsTooCloseInList(List<Vector2> positions, float x, float z, float minDistSq)
        {
            foreach (var pos in positions)
            {
                float dx = pos.X - x;
                float dz = pos.Y - z;
                if (dx * dx + dz * dz < minDistSq)
                    return true;
            }

            return false;
        }

        #endregion

        #region Main Brush Operations

        private struct PlacementContext
        {
            public Dictionary<IWadObject, BoundingBox?> BoundsCache;
            public Dictionary<Room, List<Vector2>> PosCache;
        }

        // Main object placement operation.

        public List<PositionBasedObjectInstance> PlaceObjectsWithBrush(Room room, float x, float z,
           SectorRegion? sectorConstraint = null)
        {
            var   shape   = Brush().Shape;
            float radius  = Brush().Radius;
            float density = Brush().Density;

            var placedObjects = new List<PositionBasedObjectInstance>();

            // Min distance for spacing (derived from density, in world units).
            float cellSizeWorld = Level.SectorSizeUnit / (float)Math.Sqrt(Math.Max(0.01f, density));
            float minDistWorld = cellSizeWorld * 0.5f;
            float minDistSq = minDistWorld * minDistWorld;

            var rooms = GetBrushRooms(room, Brush().PlaceInAdjacentRooms);
            int targetCount = GetTargetObjectCount(radius, density, shape);

            // Build per-call context: bounds cache (shared across rooms) + position cache (per room).
            var context = new PlacementContext
            {
                BoundsCache = new Dictionary<IWadObject, BoundingBox?>(),
                PosCache = new Dictionary<Room, List<Vector2>>()
            };

            foreach (var r in rooms)
            {
                var posList = new List<Vector2>();

                foreach (var obj in r.Objects)
                    if (obj is PositionBasedObjectInstance pObj && MatchesChosen(pObj, picks.ChosenItems))
                        posList.Add(new Vector2(obj.Position.X, obj.Position.Z));

                context.PosCache[r] = posList;
            }

            foreach (var targetRoom in rooms)
            {
                var offset = room.WorldPos - targetRoom.WorldPos;
                float localCenterX = x + offset.X;
                float localCenterZ = z + offset.Z;
                SectorRegion? localConstraint = MoveConstraint(sectorConstraint, room, targetRoom);

                int existingCount = CountMatchingObjectsInArea(context.PosCache[targetRoom], localCenterX, localCenterZ, radius, shape);
                if (existingCount >= targetCount)
                    continue;

                int toPlace = targetCount - existingCount;

                var candidates = GenerateCandidatePositions(localCenterX, localCenterZ, radius, density, shape);
                ShuffleList(candidates);

                int placed = 0;

                foreach (var candidate in candidates)
                {
                    if (placed >= toPlace)
                        break;

                    var chosenItem = picks.ChosenItems[random.Next(picks.ChosenItems.Count)];

                    if (!TryPlaceObject(session.Level, targetRoom, candidate, chosenItem,
                        minDistSq, ref context, localConstraint, out var instance))
                        continue;

                    placedObjects.Add(instance);
                    placed++;
                }
            }

            document.AnnounceObjectChange(placedObjects, ObjectChangeType.Add);
            return placedObjects;
        }

        // Individual object placement attempt.

        private bool TryPlaceObject(Level level, Room targetRoom,
            Vector2 candidate, IWadObject chosenItem, float minDistSq, ref PlacementContext context, SectorRegion? sectorConstraint,
            [NotNullWhen(true)] out PositionBasedObjectInstance? instance)
        {
            var config = Brush();

            instance = null;
            float worldX = candidate.X;
            float worldZ = candidate.Y;

            int sectorX = (int)(worldX / Level.SectorSizeUnit);
            int sectorZ = (int)(worldZ / Level.SectorSizeUnit);

            if (!IsValidFloorPosition(targetRoom, sectorX, sectorZ))
                return false;

            if (!IsWithinConstraint(sectorX, sectorZ, sectorConstraint))
                return false;

            var placementRoom = targetRoom;
            float placeX = worldX;
            float placeZ = worldZ;

            // Probe through floor portals to find the actual room and position.
            if (config.PlaceInAdjacentRooms)
            {
                var resolved = ResolveFloorRoom(targetRoom, worldX, worldZ);
                placementRoom = resolved.Room;
                placeX = resolved.LocalX;
                placeZ = resolved.LocalZ;
            }
            else
            {
                // Skip positions over traversable floor portals (would fall into room below)
                // and over non-solid partial portals with ambiguous geometry.
                var resolved = ResolveFloorRoom(targetRoom, worldX, worldZ);
                if (resolved.Room != targetRoom || IsOnNonSolidPortal(targetRoom, worldX, worldZ))
                    return false;
            }

            // A flip room takes no moveables; the other chosen objects are still placed.
            if (placementRoom.IsAlternate && chosenItem is WadMoveable)
                return false;

            // Use cached position list instead of scanning room.Objects on every candidate
            if (!context.PosCache.TryGetValue(placementRoom, out var posList))
            {
                posList = new List<Vector2>();
                context.PosCache[placementRoom] = posList;
            }

            if (IsTooCloseInList(posList, placeX, placeZ, minDistSq))
                return false;

            bool randomRot = config.RandomizeRotation && modes.Tool.Tool != EditorToolType.Line;

            float rotY;
            if (config.FollowMouseDirection)
            {
                rotY = MouseDirectionAngle ?? config.Rotation;
                if (randomRot)
                    rotY += ((float)random.NextDouble() - 0.5f) * 45.0f;

                rotY = (rotY % 360.0f + 360.0f) % 360.0f;
            }
            else if (randomRot)
            {
                rotY = (float)(random.NextDouble() * 360.0f);
            }
            else
            {
                rotY = config.Rotation;
            }

            if (config.Orthogonal)
                rotY = (rotY + 90.0f) % 360.0f;

            float scale = 1.0f;

            if (config.RandomizeScale && chosenItem is WadStatic or ImportedGeometry)
                scale = config.ScaleMin + (float)random.NextDouble() * (config.ScaleMax - config.ScaleMin);

            // Determine Y position in the placement room (use cached bounds to avoid repeated wad look-ups).
            if (!context.BoundsCache.TryGetValue(chosenItem, out var bbox))
            {
                bbox = GetItemBoundingBox(level, chosenItem);
                context.BoundsCache[chosenItem] = bbox;
            }

            float yPos;

            if (config.FitToGround && bbox.HasValue)
            {
                float? safeHeight = GetSafePlacementHeight(placementRoom, new Vector3(placeX, 0, placeZ), rotY, scale, bbox.Value);
                if (!safeHeight.HasValue)
                    return false;

                yPos = safeHeight.Value;
            }
            else
            {
                float? floorH = GetFloorHeightAtPoint(placementRoom, placeX, placeZ);
                if (!floorH.HasValue)
                    return false;

                yPos = floorH.Value;
            }

            instance = CreateObjectInstance(chosenItem) ?? throw new ArgumentException("The brush can only place statics, moveables and imported geometry.", nameof(chosenItem));
            instance.Position = new Vector3(placeX, yPos, placeZ);

            if (instance is IRotateableY rotatable)
                rotatable.RotationY = rotY;

            if (instance is IScaleable scaleable && config.RandomizeScale)
                scaleable.Scale = scale;

            placementRoom.AddObject(level, instance);
            lighting.UpdateRooms(LitRooms.Of(instance));

            // Record newly placed position in the cache for subsequent distance checks within this stroke.
            context.PosCache[placementRoom].Add(new Vector2(placeX, placeZ));

            return true;
        }

        // Main object erase operation, in two parts: the objects are picked first, so that the caller records the undo while they are
        // still part of their rooms, and deletes them afterwards (ObjectsDeletionUndoInstance.Delete).
        public List<PositionBasedObjectInstance> CollectObjectsToErase(Room room,
            float centerWorldX, float centerWorldZ, SectorRegion? sectorConstraint = null)
        {
            var   shape          = Brush().Shape;
            float radius         = Brush().Radius;
            float density        = Brush().Density;
            bool  adjacent       = Brush().PlaceInAdjacentRooms;
            bool  filterByChosen = KeyboardState.ModifierKeys.HasFlag(Keys.Shift);

            int targetCount = GetTargetObjectCount(radius, density * 0.3f, shape);

            var picked = new List<PositionBasedObjectInstance>();
            var rooms = GetBrushRooms(room, adjacent);

            foreach (var targetRoom in rooms)
            {
                if (picked.Count >= targetCount)
                    break;

                var offset = room.WorldPos - targetRoom.WorldPos;
                float localCenterX = centerWorldX + offset.X;
                float localCenterZ = centerWorldZ + offset.Z;

                var toRemove = CollectObjectsInBrushArea(targetRoom, localCenterX, localCenterZ, radius, shape, filterByChosen ? picks.ChosenItems : null,
                    MoveConstraint(sectorConstraint, room, targetRoom));

                // Shuffle, so removal is spatially random rather than biased by iteration order.
                ShuffleList(toRemove);

                picked.AddRange(toRemove.Take(targetCount - picked.Count));
            }

            return picked;
        }

        private static List<PositionBasedObjectInstance> CollectObjectsInBrushArea(Room room, float centerWorldX, float centerWorldZ, float radius,
            ObjectBrushShape shape, IReadOnlyList<IWadObject>? chosenItems, SectorRegion? sectorConstraint)
        {
            var result = new List<PositionBasedObjectInstance>();

            foreach (var obj in room.Objects)
            {
                if (!(obj is ItemInstance || obj is ImportedGeometryInstance))
                    continue;

                if (chosenItems is not null && !MatchesChosen(obj, chosenItems))
                    continue;

                if (sectorConstraint.HasValue)
                {
                    int sx = (int)(obj.Position.X / Level.SectorSizeUnit);
                    int sz = (int)(obj.Position.Z / Level.SectorSizeUnit);
                    if (!IsWithinConstraint(sx, sz, sectorConstraint))
                        continue;
                }

                float rotY  = (obj as IRotateableY)?.RotationY ?? 0.0f;
                float scale = (obj as IScaleable)?.Scale ?? 1.0f;

                var bbox = GetBoundingBox(obj);
                if (DoesBoundingBoxIntersectBrush(obj.Position.X, obj.Position.Z, rotY, scale, bbox, centerWorldX, centerWorldZ, radius, shape))
                    result.Add(obj as PositionBasedObjectInstance);
            }
            return result;
        }

        private static BoundingBox? GetBoundingBox(ObjectInstance obj)
        {
            BoundingBox? bbox = null;

            if (obj is ItemInstance item)
            {
                bbox = GetItemBoundingBox(obj.Room.Level, item.ItemType.IsStatic
                    ? obj.Room.Level.Settings?.WadTryGetStatic(item.ItemType.StaticId)
                    : obj.Room.Level.Settings?.WadTryGetMoveable(item.ItemType.MoveableId));
            }
            else if (obj is ImportedGeometryInstance geoInst && geoInst.Model != null)
                bbox = GetItemBoundingBox(obj.Room.Level, geoInst.Model);

            return bbox;
        }

        private void ShuffleList<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        #endregion

        #region Selection Tool

        // Selects or deselects objects within brush radius.
        // Ctrl deselects, Shift limits to current ChosenItems only.

        public void SelectObjectsWithBrush(Room room, float centerWorldX, float centerWorldZ,
            SectorRegion? sectorConstraint, HashSet<ObjectInstance>? processedObjects = null, bool deselect = false)
        {
            var shape     = Brush().Shape;
            float radius  = Brush().Radius;
            bool adjacent = Brush().PlaceInAdjacentRooms;
            bool filter   = KeyboardState.ModifierKeys.HasFlag(Keys.Shift);

            var rooms = GetBrushRooms(room, adjacent);
            var objectsInArea = new List<PositionBasedObjectInstance>();

            foreach (var targetRoom in rooms)
            {
                var offset = room.WorldPos - targetRoom.WorldPos;
                float localCenterX = centerWorldX + offset.X;
                float localCenterZ = centerWorldZ + offset.Z;
                SectorRegion? localConstraint = MoveConstraint(sectorConstraint, room, targetRoom);

                foreach (var obj in targetRoom.Objects)
                {
                    if (!(obj is ItemInstance || obj is ImportedGeometryInstance))
                        continue;

                    // Skip objects already processed during this stroke.
                    if (processedObjects is not null && processedObjects.Contains(obj))
                        continue;

                    if (filter && !MatchesChosen(obj, picks.ChosenItems))
                        continue;

                    if (localConstraint.HasValue)
                    {
                        int sx = (int)(obj.Position.X / Level.SectorSizeUnit);
                        int sz = (int)(obj.Position.Z / Level.SectorSizeUnit);
                        if (!IsWithinConstraint(sx, sz, localConstraint))
                            continue;
                    }

                    float rotY  = (obj as IRotateableY)?.RotationY ?? 0.0f;
                    float scale = (obj as IScaleable)?.Scale ?? 1.0f;

                    var bbox = GetBoundingBox(obj);
                    if (DoesBoundingBoxIntersectBrush(obj.Position.X, obj.Position.Z, rotY, scale, bbox, localCenterX, localCenterZ, radius, shape))
                        objectsInArea.Add(obj as PositionBasedObjectInstance);
                }
            }

            if (objectsInArea.Count == 0)
                return;

            // Mark all newly found objects as processed for this stroke.
            if (processedObjects is not null)
            {
                foreach (var obj in objectsInArea)
                    processedObjects.Add(obj);
            }

            if (deselect)
            {
                // Deselect all objects in the brush area from current selection.
                if (selection.Object is ObjectGroup group)
                {
                    var remaining = group.Where(o => !objectsInArea.Contains(o)).ToList();
                    if (remaining.Count == 0)
                        selection.SelectObject(null);
                    else if (remaining.Count == 1)
                        selection.SelectObject(remaining[0]);
                    else
                        selection.SelectObject(new ObjectGroup(remaining));
                }
                else if (objectsInArea.Any(o => o == selection.Object))
                {
                    selection.SelectObject(null);
                }
            }
            else
            {
                // Only select objects not already in the current selection.
                foreach (var obj in objectsInArea)
                {
                    bool alreadySelected = selection.Object == obj ||
                        selection.Object is ObjectGroup existing && existing.Contains(obj);
                    if (!alreadySelected)
                        objects.ToggleSelection(obj);
                }
            }
        }

        #endregion

        #region Pencil Tool

        // Computes spacing for seamless line placement along the rotation direction.
        // Uses bounding box Z extent (local depth axis) of the first chosen item, or X if orthogonal.

        public float ComputeLineSpacing()
        {
            if (picks.ChosenItems.Count == 0)
                return Brush().Radius;

            var bbox = GetItemBoundingBox(session.Level, picks.ChosenItems[0]);
            if (!bbox.HasValue)
                return Brush().Radius;

            float scale = Brush().RandomizeScale
                ? (Brush().ScaleMin + Brush().ScaleMax) / 2.0f
                : 1.0f;

            float extent = Brush().Orthogonal
                ? (bbox.Value.Maximum.X - bbox.Value.Minimum.X) * scale
                : (bbox.Value.Maximum.Z - bbox.Value.Minimum.Z) * scale;

            float radius = Brush().Radius;
            return extent > 0.0f ? Math.Max(extent, radius) : radius;
        }

        // Place a single object per step. Cycles through ChosenItems sequentially.
        // ObjectBrush_Radius specifies fixed interval between placed objects.
        // If Ctrl is held, advance only in the rotation direction.

        public List<PositionBasedObjectInstance> PlaceObjectWithPencil(Room room,
            float centerWorldX, float centerWorldZ, ref int itemIndex, SectorRegion? sectorConstraint, bool skipOverlapCheck = false)
        {
            float radius     = Brush().Radius;
            bool  adjacent   = Brush().PlaceInAdjacentRooms;
            bool  orthogonal = Brush().Orthogonal;

            var placedObjects = new List<PositionBasedObjectInstance>();
            var level = session.Level;

            // Build bbox cache.
            var bboxCache = new Dictionary<IWadObject, BoundingBox?>();

            // Select the item to place.
            var chosenItem = picks.ChosenItems[itemIndex % picks.ChosenItems.Count];

            // Check if placement would overlap with any existing object of any chosen type.
            if (!bboxCache.TryGetValue(chosenItem, out var bbox))
            {
                bbox = GetItemBoundingBox(level, chosenItem);
                bboxCache[chosenItem] = bbox;
            }

            // Compute minimum distance from bounding box for seamless placement.
            // Use X extent if orthogonal flag adds a 90-degree rotation to placed objects.
            float minDist = radius;
            if (bbox.HasValue)
            {
                float extent = orthogonal
                    ? bbox.Value.Maximum.X - bbox.Value.Minimum.X
                    : bbox.Value.Maximum.Z - bbox.Value.Minimum.Z;

                if (extent > 0.0f)
                    minDist = Math.Max(extent, radius);
            }
            float minDistSq = minDist * minDist;

            var rooms = GetBrushRooms(room, adjacent);

            foreach (var targetRoom in rooms)
            {
                // Check for overlap with existing objects, unless the caller opted out (e.g. Ctrl+pencil line mode).
                bool tooClose = false;
                var offset = room.WorldPos - targetRoom.WorldPos;
                float localX = centerWorldX + offset.X;
                float localZ = centerWorldZ + offset.Z;

                if (!skipOverlapCheck)
                {
                    foreach (var obj in targetRoom.Objects)
                    {
                        if (obj is PositionBasedObjectInstance pObj && MatchesChosen(pObj, picks.ChosenItems))
                        {
                            float dx = obj.Position.X - localX;
                            float dz = obj.Position.Z - localZ;
                            if (dx * dx + dz * dz < minDistSq)
                            {
                                tooClose = true;
                                break;
                            }
                        }
                    }
                }

                if (tooClose)
                    continue;

                var context = new PlacementContext
                {
                    BoundsCache = bboxCache,
                    PosCache = new Dictionary<Room, List<Vector2>>()
                };

                var candidate = new Vector2(localX, localZ);
                if (TryPlaceObject(level, targetRoom, candidate, chosenItem, 0, ref context,
                    MoveConstraint(sectorConstraint, room, targetRoom), out var instance))
                {
                    placedObjects.Add(instance);
                    itemIndex++;
                    break;
                }
            }

            document.AnnounceObjectChange(placedObjects, ObjectChangeType.Add);
            return placedObjects;
        }

        #endregion

        #region Fill Tool

        // Fill a defined area with objects using density setting.

        public List<PositionBasedObjectInstance> FillAreaWithObjects(Room room,
            IReadOnlyList<IWadObject> chosenItems, SectorRegion region)
        {
            RectangleInt2 area = region.Bounds;
            float density = Brush().Density;
            bool adjacent = Brush().PlaceInAdjacentRooms;

            var placedObjects = new List<PositionBasedObjectInstance>();
            var level = session.Level;

            // Calculate center and extent of area in world units.
            float areaMinX = area.X0 * Level.SectorSizeUnit;
            float areaMinZ = area.Y0 * Level.SectorSizeUnit;
            float areaMaxX = (area.X1 + 1) * Level.SectorSizeUnit;
            float areaMaxZ = (area.Y1 + 1) * Level.SectorSizeUnit;

            // Generate candidate positions using density.
            float cellSizeWorld = Level.SectorSizeUnit / (float)Math.Sqrt(Math.Max(0.01f, density));
            float minDistWorld = cellSizeWorld * 0.5f;
            float minDistSq = minDistWorld * minDistWorld;

            var context = new PlacementContext
            {
                BoundsCache = new Dictionary<IWadObject, BoundingBox?>(),
                PosCache = new Dictionary<Room, List<Vector2>>()
            };

            // Pre-populate position cache.
            var rooms = GetBrushRooms(room, adjacent);
            foreach (var r in rooms)
            {
                var posList = new List<Vector2>();
                foreach (var obj in r.Objects)
                {
                    if (obj is PositionBasedObjectInstance pObj && MatchesChosen(pObj, chosenItems))
                        posList.Add(new Vector2(obj.Position.X, obj.Position.Z));
                }
                context.PosCache[r] = posList;
            }

            // Generate candidates within the area.
            int gridMinX = (int)Math.Floor(areaMinX / cellSizeWorld);
            int gridMaxX = (int)Math.Ceiling(areaMaxX / cellSizeWorld);
            int gridMinZ = (int)Math.Floor(areaMinZ / cellSizeWorld);
            int gridMaxZ = (int)Math.Ceiling(areaMaxZ / cellSizeWorld);

            var candidates = new List<Vector2>();
            for (int gridX = gridMinX; gridX <= gridMaxX; gridX++)
            {
                for (int gridZ = gridMinZ; gridZ <= gridMaxZ; gridZ++)
                {
                    float posX = (gridX + (float)random.NextDouble()) * cellSizeWorld;
                    float posZ = (gridZ + (float)random.NextDouble()) * cellSizeWorld;

                    if (posX >= areaMinX && posX < areaMaxX && posZ >= areaMinZ && posZ < areaMaxZ)
                        candidates.Add(new Vector2(posX, posZ));
                }
            }

            ShuffleList(candidates);

            foreach (var targetRoom in rooms)
            {
                var offset = room.WorldPos - targetRoom.WorldPos;
                SectorRegion? localRegion = MoveConstraint(region, room, targetRoom);

                foreach (var candidate in candidates)
                {
                    var localCandidate = new Vector2(candidate.X + offset.X, candidate.Y + offset.Z);
                    var chosenItem = chosenItems[random.Next(chosenItems.Count)];

                    if (TryPlaceObject(level, targetRoom, localCandidate, chosenItem, minDistSq, ref context,
                        localRegion, out var instance))
                        placedObjects.Add(instance);
                }
            }

            document.AnnounceObjectChange(placedObjects, ObjectChangeType.Add);
            return placedObjects;
        }

        #endregion
    }
}
