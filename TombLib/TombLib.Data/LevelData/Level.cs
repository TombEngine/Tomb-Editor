using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombLib.IO;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData
{
    public class Level
    {
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();

        public const float SectorSizeUnit = 1024.0f;
        public const float HalfSectorSizeUnit = SectorSizeUnit / 2.0f;
        public const int FullClickHeight = 256;

        public const short MaxNumberOfRooms = 1024;

        public Room[] Rooms { get; } = new Room[MaxNumberOfRooms]; // Rooms in level
        public LevelSettings Settings { get; private set; } = new LevelSettings();
        public ScriptIdTable<IHasScriptID> GlobalScriptingIdsTable { get; } = new ScriptIdTable<IHasScriptID>();

        /// <summary>
        /// The level file as it was when this level was read from it or saved to it last, or null when neither happened. Backups do not count.
        /// </summary>
        public DiskFileStamp KnownFile { get; set; }

        /// <summary>
        /// Whether parts of the file that this level was read from could not be read. They are missing from the level, so a save over the file loses them for good.
        /// </summary>
        public bool HasDamagedData { get; set; }

#nullable enable
        /// <summary>
        /// What the loader changed in this level because the version that saved it used it differently, as a text for the user, or <see langword="null"/> when it changed nothing.
        /// </summary>
        public string? RepairMessage { get; set; }

        /// <summary>
        /// What else was left out or could not be used when this level was read, as texts for the user, or <see langword="null"/> for a level that was not opened or imported by the user, such as a new one.
        /// </summary>
        public IReadOnlyList<string>? LoadWarnings { get; set; }

        /// <summary>
        /// What extensions keep in the level file, also those that are not installed. It belongs to the file and not to a room or an object.
        /// </summary>
        public ExtensionParts ExtensionParts { get; set; } = ExtensionParts.None;
#nullable restore

        public List<Room> ExistingRooms => Rooms.Where(r => r != null).ToList();
        public List<Room> VerticallyConnectedRooms => ExistingRooms.Where(r => r.Portals.Any(p => p.Direction == PortalDirection.Floor || p.Direction == PortalDirection.Ceiling)).ToList();

        public static Level CreateSimpleLevel(TRVersion.Game version = TRVersion.Game.TRNG)
        {
            logger.Info("Creating new empty level");

            Level result = new Level();
            result.Settings.GameVersion = version;
            result.Settings.ConvertLevelExtension();

            if (result.Rooms[0] == null)
                result.Rooms[0] = new Room(result, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, result.Settings.DefaultAmbientLight, "Room 0");
            return result;
        }

        public HashSet<Room> GetConnectedRooms(IEnumerable<Room> startingRooms)
        {
            var result = new HashSet<Room>();
            foreach (Room startingRoom in startingRooms)
            {
                GetConnectedRoomsRecursively(result, startingRoom);
                GetConnectedRoomsRecursively(result, startingRoom.AlternateOpposite);
            }
            return result;
        }

        public HashSet<Room> GetConnectedRooms(Room startingRoom)
        {
            var result = new HashSet<Room>();
            GetConnectedRoomsRecursively(result, startingRoom);
            GetConnectedRoomsRecursively(result, startingRoom.AlternateOpposite);
            return result;
        }

        public int GetLowestRoomGroupPoint(HashSet<Room> roomGroup)
        {
            int lowestPoint = int.MaxValue;

            foreach (Room room in roomGroup)
            {
                int current = Clicks.FromWorld(room.Position.Y) + Clicks.FromWorld(room.GetLowestCorner());

                if (lowestPoint > current)
                    lowestPoint = current;
            }

            return lowestPoint;
        }

        public int GetHighestRoomGroupPoint(HashSet<Room> roomGroup)
        {
            int highestPoint = int.MinValue;

            foreach (Room room in roomGroup)
            {
                int current = Clicks.FromWorld(room.Position.Y) + Clicks.FromWorld(room.GetHighestCorner());

                if (highestPoint < current)
                    highestPoint = current;
            }

            return highestPoint;
        }

        public Room GetNearbyRoomBelow(HashSet<Room> roomGroup, HashSet<Room> roomsToCheck, int height, int tolerance)
        {
            var roomsOutsideGroup = roomsToCheck.Where(r => !roomGroup.Contains(r) && r != null).ToList();
            if (roomsOutsideGroup == null || roomsOutsideGroup.Count() == 0)
                return null;
            else
                return roomsOutsideGroup.FirstOrDefault(r
                    => height < Clicks.FromWorld(r.Position.Y) + Clicks.FromWorld(r.GetHighestCorner()) + tolerance
                    && height >= Clicks.FromWorld(r.Position.Y) + Clicks.FromWorld(r.GetHighestCorner()) - tolerance);
        }

        public Room GetNearbyRoomAbove(HashSet<Room> roomGroup, HashSet<Room> roomsToCheck, int height, int tolerance)
        {
            var roomsOutsideGroup = roomsToCheck.Where(r => !roomGroup.Contains(r) && r != null).ToList();
            if (roomsOutsideGroup == null || roomsOutsideGroup.Count() == 0)
                return null;
            else
                return roomsOutsideGroup.FirstOrDefault(r
                    => height < Clicks.FromWorld(r.Position.Y) + Clicks.FromWorld(r.GetLowestCorner()) + tolerance
                    && height >= Clicks.FromWorld(r.Position.Y) + Clicks.FromWorld(r.GetLowestCorner()) - tolerance);
        }

        public List<TriggerInstance> GetAllTriggersPointingToObject(ObjectInstance instance)
        {
            var triggers = new List<TriggerInstance>();
            foreach (var room in ExistingRooms)
                foreach (var trigger in room.Triggers)
                    if (trigger.IsPointingTo(instance))
                        triggers.Add(trigger);
            return triggers;
        }

        private void GetConnectedRoomsRecursively(HashSet<Room> result, Room startingRoom)
        {
            if (startingRoom == null || result.Contains(startingRoom))
                return;

            result.Add(startingRoom);
            foreach (var portal in startingRoom.Portals)
            {
                GetConnectedRoomsRecursively(result, portal.AdjoiningRoom);
                GetConnectedRoomsRecursively(result, portal.AdjoiningRoom?.AlternateOpposite);
            }
        }

        public IEnumerable<Room> GetVerticallyAscendingRoomList(Predicate<Room> checkRoom)
        {
            var roomList = new List<KeyValuePair<float, Room>>();
            foreach (Room room in Rooms)
                if (room != null && checkRoom(room))
                    roomList.Add(new KeyValuePair<float, Room>(room.Position.Y + room.GetHighestCorner(), room));
            var result = roomList
                .OrderBy(roomPair => roomPair.Key) // don't use the Sort member function because it is unstable!
                .ThenBy(roomPair => roomPair.Value.AlternateBaseRoom == null)
                .Select(roomKey => roomKey.Value).ToList();
            return result;
        }

        public int GetFreeRoomIndex()
        {
            // Search the first free room
            for (int i = 0; i < Rooms.Length; i++)
                if (Rooms[i] == null)
                    return i;
            throw new Exception("A maximum number of " + MaxNumberOfRooms + " rooms has been reached. Unable to add room.");
        }

        public int AssignRoomToFree(Room room)
        {
            int result = GetFreeRoomIndex();
            Rooms[result] = room;
            return result;
        }

        public List<Room> DeleteRoom(Room room)
        {
            for (int i = 0; i < Rooms.Length; ++i)
                if (Rooms[i] == room)
                {
                    var result = room.Delete(this);
                    Rooms[i] = null;
                    return result;
                }
            throw new ArgumentException("The room does not belong to the level from which it should be removed.");
        }

        public void DeleteRoomWithAlternate(Room room)
        {
            DeleteRoom(room);
            if (room.AlternateOpposite != null)
                DeleteRoom(room.AlternateOpposite);
        }

#nullable enable
        /// <summary>
        /// Tells whether a trigger can point at the object, so that deleting the object removes triggers.
        /// </summary>
        public static bool IsTriggerTarget(ObjectInstance instance)
            => instance is MoveableInstance || instance is StaticInstance || instance is CameraInstance ||
               instance is FlybyCameraInstance || instance is SinkInstance || instance is SoundSourceInstance;

        /// <summary>
        /// Finds the triggers of every room by the objects they point at, in one pass over the level. A trigger is listed once for each object
        /// that is its target, its timer or its extra (a flip effect that works on one static mesh keeps the mesh in its timer). These are the
        /// triggers that <see cref="DeleteTriggersForObject"/> removes with the object.
        /// </summary>
        public Dictionary<ObjectInstance, List<TriggerInstance>> GetTriggersByReference()
        {
            var result = new Dictionary<ObjectInstance, List<TriggerInstance>>(ReferenceEqualityComparer.Instance);

            foreach (var room in Rooms)
            {
                if (room is null)
                    continue;

                foreach (var trigger in room.Triggers)
                {
                    AddReference(result, trigger, trigger.Target);
                    AddReference(result, trigger, trigger.Timer);
                    AddReference(result, trigger, trigger.Extra);
                }
            }

            return result;
        }

        private static void AddReference(Dictionary<ObjectInstance, List<TriggerInstance>> result, TriggerInstance trigger, ITriggerParameter? parameter)
        {
            if (parameter is not ObjectInstance target || !IsTriggerTarget(target))
                return;

            if (!result.TryGetValue(target, out var triggers))
                result[target] = triggers = [];

            // The same object can be the target and the timer of one trigger; the parameters of a trigger are added one after another.
            if (triggers.Count == 0 || !ReferenceEquals(triggers[^1], trigger))
                triggers.Add(trigger);
        }

        /// <summary>
        /// Finds the triggers that deleting the objects and the rooms removes with them: the triggers that point at one of the objects through their
        /// target, timer or extra, and the triggers that point at one of the rooms the same way. The triggers are found wherever they are, so the
        /// caller leaves out the ones that it deletes anyway.
        /// </summary>
        public HashSet<TriggerInstance> FindTriggersPointingAt(IReadOnlyCollection<ObjectInstance> objects, IReadOnlyCollection<Room> rooms)
        {
            var result = new HashSet<TriggerInstance>(ReferenceEqualityComparer.Instance);

            if (objects.Count > 0)
            {
                var byReference = GetTriggersByReference();

                foreach (var instance in objects)
                {
                    if (byReference.TryGetValue(instance, out var triggers))
                        result.UnionWith(triggers);
                }
            }

            if (rooms.Count == 0)
                return result;

            foreach (var room in Rooms)
            {
                if (room is null)
                    continue;

                foreach (var trigger in room.Triggers)
                {
                    if (rooms.Any(trigger.IsPointingTo))
                        result.Add(trigger);
                }
            }

            return result;
        }

        /// <summary>
        /// Points the triggers of every room that hold one of the given rooms through their target, timer or extra at the room that replaces
        /// it: a room that is merged into another one, or a room that a rotation or mirror replaces with a new instance. What the extensions keep
        /// follows too. Returns the rooms that hold a trigger that changed.
        /// </summary>
        public List<Room> ReplaceRoomReferences(IReadOnlyDictionary<Room, Room> replacements)
        {
            var changed = new HashSet<Room>();

            foreach (var (old, current) in replacements)
                ExtensionParts = ExtensionParts.Follow(old, current);

            foreach (var room in Rooms)
            {
                if (room is null)
                    continue;

                foreach (var trigger in room.Triggers)
                {
                    if (!replacements.Keys.Any(trigger.IsPointingTo))
                        continue;

                    trigger.TransformRoomReferences(old => replacements.GetValueOrDefault(old, old));
                    changed.Add(room);
                }
            }

            return [.. changed];
        }

        /// <summary>
        /// Removes the triggers that point at the object through their target, their timer or their extra (the ones the object cannot be
        /// triggered without, and the ones that would be left pointing at an object that is no longer part of the level). The triggers keep
        /// their parameters, so that an undo can put them back as they were. A group removes the triggers of every member.
        /// Returns the rooms that lost a trigger.
        /// </summary>
        public List<Room> DeleteTriggersForObject(ObjectInstance instance)
        {
            if (instance is ObjectGroup group)
                return group.SelectMany(DeleteTriggersForObject).Distinct().ToList();

            return IsTriggerTarget(instance) ? RemoveTriggersPointingAt(instance) : [];
        }

        /// <summary>
        /// Removes the triggers of every room that point at the room through their target, their timer or their extra, like
        /// <see cref="DeleteTriggersForObject"/> does for an object. Returns the rooms that lost a trigger.
        /// </summary>
        public List<Room> DeleteTriggersForRoom(Room room)
            => RemoveTriggersPointingAt(room);

        private List<Room> RemoveTriggersPointingAt(ITriggerParameter parameter)
        {
            var triggersToRemove = new List<TriggerInstance>();

            foreach (var room in Rooms)
            {
                if (room is null)
                    continue;

                foreach (var trigger in room.Triggers)
                {
                    if (trigger.IsPointingTo(parameter))
                        triggersToRemove.Add(trigger);
                }
            }

            // Only the rooms that lost a trigger are affected.
            var affected = new HashSet<Room>();

            foreach (var trigger in triggersToRemove)
            {
                affected.Add(trigger.Room);
                trigger.Room.RemoveObject(this, trigger);
            }

            return [.. affected];
        }
#nullable restore

        public void MergeFrom(Level otherLevel, bool unifyData, Action<LevelSettings> applyLevelSettings = null)
        {
            IReadOnlyList<ObjectInstance> oldObjects = ExistingRooms.SelectMany(room => room.AnyObjects).ToList();
            IReadOnlyList<Room> otherRooms = otherLevel.ExistingRooms;

            // Merge rooms
            for (int i = 0; i < otherRooms.Count; ++i)
                try
                {
                    AssignRoomToFree(otherRooms[i]);
                }
                catch
                { // If we fail, roll back the changes...
                    while (i > 0)
                        DeleteRoomWithAlternate(otherRooms[--i]);
                    throw;
                }

            // Merge dependencies like imported geometries, textures (and wads in the future?)
            LevelSettings newSettings = applyLevelSettings == null ? Settings : Settings.Clone();
            newSettings.Textures = Settings.Textures.ToList(); // Make sure the same references are used.
            newSettings.ImportedGeometries = Settings.ImportedGeometries.ToList();
            var copyInstance = new CopyDependentLevelSettingsArgs(oldObjects, newSettings, otherLevel.Settings, unifyData);
            foreach (Room room in otherRooms)
                DependentLevelSettings.Copy(room, copyInstance);
            applyLevelSettings?.Invoke(newSettings);

            // The objects are new here, so they bring no ID that the game does not use.
            if (!Settings.Engine.Objects.HasScriptIds)
                foreach (IHasScriptID scripted in otherRooms.SelectMany(room => room.Objects).OfType<IHasScriptID>())
                    scripted.ScriptId = null;

            GlobalScriptingIdsTable.MergeFrom(otherLevel.GlobalScriptingIdsTable, @object => @object.ScriptId = null);
            foreach (Room room in otherRooms)
                room.Level = this;
        }

        public IReadOnlyList<Room> TransformRooms(IEnumerable<Room> roomsToRotate, RectTransformation transformation, VectorInt2 center)
        {
            roomsToRotate = roomsToRotate.SelectMany(room => room.Versions).Distinct();
            Room[] oldRooms = roomsToRotate.ToArray();
            var worldCenter = new VectorInt3(center.X, 0, center.Y) * (int)SectorSizeUnit;

            // Copy rooms and sectors
            var newRooms = new Room[oldRooms.Length];
            for (int i = 0; i < oldRooms.Length; ++i)
            {
                var oldRoom = oldRooms[i];

                // Create room
                var newSize = transformation.QuadrantRotation % 2 == 0 ? oldRoom.SectorSize : new VectorInt2(oldRoom.NumZSectors, oldRoom.NumXSectors);
                var newRoom = RoomCopy.Create(oldRoom, this, obj => false); // This is a waste of computing power: All sectors are copied and immediately afterwards thrown away because the room needs to get resized.
                RoomArea.Resize(newRoom, this, new RectangleInt2(0, 0, newSize.X - 1, newSize.Y - 1));

                // The new room takes the place of the old one. Both rooms of a flip pair are transformed, so each keeps the group that the triggers flip it with.
                newRoom.Name = oldRoom.Name;
                newRoom.AlternateGroup = oldRoom.AlternateGroup;

                // Assign position
                var roomCenter = oldRoom.WorldPos + new VectorInt3(oldRoom.NumXSectors, 0, oldRoom.NumZSectors) * 512;
                roomCenter -= worldCenter;
                roomCenter = transformation.TransformVecInt3(roomCenter, oldRoom.NumXSectors, oldRoom.NumZSectors);
                roomCenter += worldCenter;
                newRoom.WorldPos = roomCenter - new VectorInt3(newSize.X, 0, newSize.Y) * 512;

                // Copy sectors
                for (int z = 0; z < oldRoom.NumZSectors; ++z)
                    for (int x = 0; x < oldRoom.NumXSectors; ++x)
                    {
                        VectorInt2 newSectorPosition = transformation.Transform(new VectorInt2(x, z), oldRoom.SectorSize);
                        newRoom.Sectors[newSectorPosition.X, newSectorPosition.Y] = oldRoom.Sectors[x, z].Clone();
                        newRoom.Sectors[newSectorPosition.X, newSectorPosition.Y].Transform(transformation, null,
                            oldFace => oldRoom.GetFaceShape(x, z, oldFace), oldFace => oldRoom.Plain.IsCutAlongXEqualsZ(x, z, oldFace));
                    }
                newRooms[i] = newRoom;
            }

            // Move objects to new rooms
            for (int i = 0; i < oldRooms.Length; ++i)
            {
                Room oldRoom = oldRooms[i];
                Room newRoom = newRooms[i];

                // Copy objects
                List<ObjectInstance> objects = oldRoom.AnyObjects.ToList();
                foreach (ObjectInstance @object in objects)
                {
                    oldRoom.RemoveObjectAndSingularPortalAndKeepAlive(this, @object);
                    @object.Transform(transformation, oldRoom.SectorSize);
                    @object.TransformRoomReferences(room =>
                    {
                        int index = Array.IndexOf(oldRooms, room);
                        if (index == -1)
                            return room;
                        else
                            return newRooms[index];
                    });
                    newRoom.AddObjectAndSingularPortal(this, @object);
                }
            }

            // The objects in the transformed rooms were pointed at the new rooms above. The triggers of the other rooms still hold the old rooms,
            // which are no longer part of the level once the slots below are reassigned.
            var replacements = new Dictionary<Room, Room>();
            for (int i = 0; i < oldRooms.Length; ++i)
                replacements[oldRooms[i]] = newRooms[i];
            ReplaceRoomReferences(replacements);

            // Assign new rooms
            for (int i = 0; i < oldRooms.Length; ++i)
            {
                if (oldRooms[i].AlternateRoom != null)
                    newRooms[i].AlternateRoom = newRooms[Array.IndexOf(oldRooms, oldRooms[i].AlternateRoom)];
                if (oldRooms[i].AlternateBaseRoom != null)
                    newRooms[i].AlternateBaseRoom = newRooms[Array.IndexOf(oldRooms, oldRooms[i].AlternateBaseRoom)];
            }
            for (int i = 0; i < oldRooms.Length; ++i)
            {
                int roomIndex = Array.IndexOf(Rooms, oldRooms[i]);
                Rooms[roomIndex] = newRooms[i];
            }

            return newRooms;
        }

        public IReadOnlyList<Room> TransformRooms(IEnumerable<Room> roomsToRotate, RectTransformation transformation)
        {
            IReadOnlyList<Room> rooms = roomsToRotate as IReadOnlyList<Room> ?? roomsToRotate.ToList();
            RectangleInt2 coveredArea = new RectangleInt2(int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
            foreach (Room room in rooms)
                coveredArea = coveredArea.Union(room.WorldArea);
            return TransformRooms(rooms, transformation, new VectorInt2((coveredArea.X0 + coveredArea.X1) / 2, (coveredArea.Y0 + coveredArea.Y1) / 2));
        }

        public Room[] GetRearrangedRooms(IProgressReporter progressReporter = null)
        {
            var limit = Settings.Engine.LimitOf(Limit.RoomSafeCount);

            // Don't sort anything if option is disabled or room count is less than limit
            List<Room> existingRooms = ExistingRooms;
            if (!Settings.RearrangeVerticalRooms || existingRooms.Count < limit)
                return Rooms;

            HashSet<Room> verticallyConnectedRooms = VerticallyConnectedRooms.ToHashSet();

            // Count last index of vertically connected room and sort only if it goes beyond limit
            var lastIndex = existingRooms.FindLastIndex(verticallyConnectedRooms.Contains);
            if (lastIndex < limit)
            {
                // If no any room gets beyond the limit, don't sort anything
                return Rooms;
            }
            else
            {
                // Warn user if last vertically connected room index is beyond limit
                progressReporter?.ReportInfo("Level has " + existingRooms.Count + " rooms. Vertically connected rooms were sorted.");
            }

            // Warn user if portal count is beyond absolute limit
            if (verticallyConnectedRooms.Count >= limit && !Settings.Engine.Rooms.HasVerticalPortalsToEveryRoom)
                progressReporter?.ReportWarn("Level contains " + verticallyConnectedRooms.Count + " vertically connected rooms, while maximum is " + limit + ". Some vertical portals won't be added.");

            // Put all vertically connected rooms to the beginning of the list
            return Rooms.OrderBy(r => !verticallyConnectedRooms.Contains(r)).ToArray();
        }

        /// <summary>Removes textures from the faces, the animated textures and the default texture.</summary>
        /// <param name="askIfTextureToRemove">Tells whether a texture goes.</param>
        /// <returns>The rooms whose faces lost a texture.</returns>
        public IReadOnlyList<Room> RemoveTextures(Predicate<LevelTexture> askIfTextureToRemove)
        {
            // Clean up default texture first, in case removed texture set contains it
            if (Settings.DefaultTexture.Texture != null && askIfTextureToRemove(Settings.DefaultTexture.Texture as LevelTexture))
                Settings.DefaultTexture = TextureArea.None;

            List<Room> rooms = ExistingRooms;
            bool[] isChanged = new bool[rooms.Count];

            // Remove all texture occurences from room faces
            Parallel.For(0, rooms.Count, index =>
            {
                Room room = rooms[index];

                foreach (Sector sector in room.Sectors)
                {
                    foreach (SectorFace face in sector.GetFaceTextures().Keys)
                    {
                        TextureArea currentTextureArea = sector.GetFaceTexture(face);
                        LevelTexture currentTexture = currentTextureArea.Texture as LevelTexture;
                        if (currentTexture != null && askIfTextureToRemove(currentTexture))
                        {
                            sector.SetFaceTexture(face, TextureArea.None);
                            isChanged[index] = true;
                        }
                    }

                    if (sector.Looks.ChangeAddedTextures(texture => askIfTextureToRemove((LevelTexture)texture.Texture!) ? TextureArea.None : texture) > 0)
                        isChanged[index] = true;
                }

                room.Rebuild(relight: true, highQualityLighting: true);
            });

            foreach (AnimatedTextureSet set in Settings.AnimatedTextureSets)
                set.Frames.RemoveAll(frame => askIfTextureToRemove((LevelTexture)frame.Texture));

            // Clean up empty texture sets as well
            Settings.AnimatedTextureSets.RemoveAll(set => set.Frames.Count == 0);

            return [.. rooms.Where((_, index) => isChanged[index])];
        }

        /// <summary>Gives the level other settings. The wads, textures, models and sound catalogs that it has already stay the same objects, and what used one that is gone lets go of it.</summary>
        /// <param name="newSettings">The settings.</param>
        /// <param name="objectChangedNotification">Hears of each object that lost its model.</param>
        /// <param name="roomChangedNotification">Hears of each room whose faces lost a texture.</param>
        public void ApplyNewLevelSettings(LevelSettings newSettings, Action<ObjectInstance> objectChangedNotification, Action<Room> roomChangedNotification = null)
        {
            LevelSettings oldSettings = Settings;
            Settings = newSettings;

            // Entries that were taken over from other settings still resolve their static meshes against those.
            foreach (var mergeEntry in newSettings.AutoStaticMeshMerges)
                mergeEntry.MoveTo(newSettings);

            // Wads
            {
                // Reuse old wad objects to keep references up to date
                var oldLookup = new Dictionary<ReferencedWad.UniqueIDType, ReferencedWad>();
                foreach (ReferencedWad oldWad in oldSettings.Wads)
                    oldLookup.Add(oldWad.UniqueID, oldWad);
                for (int i = 0; i < newSettings.Wads.Count; ++i)
                {
                    ReferencedWad newWad = newSettings.Wads[i];
                    ReferencedWad oldWad;
                    if (oldLookup.TryGetValue(newWad.UniqueID, out oldWad))
                    {
                        oldWad.Assign(newWad);
                        newSettings.Wads[i] = oldWad;
                        oldLookup.Remove(oldWad.UniqueID); // The same object shouldn't be matched multiple times.
                    }
                }
            }

            // Sound catalogs
            {
                // Reuse old sound catalog objects to keep references up to date
                var oldLookup = new Dictionary<ReferencedSoundCatalog.UniqueIDType, ReferencedSoundCatalog>();
                foreach (ReferencedSoundCatalog oldCatalog in oldSettings.SoundCatalogs)
                    oldLookup.Add(oldCatalog.UniqueID, oldCatalog);
                for (int i = 0; i < newSettings.SoundCatalogs.Count; ++i)
                {
                    ReferencedSoundCatalog newCatalog = newSettings.SoundCatalogs[i];
                    ReferencedSoundCatalog oldCatalog;
                    if (oldLookup.TryGetValue(newCatalog.UniqueID, out oldCatalog))
                    {
                        oldCatalog.Assign(newCatalog);
                        newSettings.SoundCatalogs[i] = oldCatalog;
                        oldLookup.Remove(oldCatalog.UniqueID); // The same object shouldn't be matched multiple times.
                    }
                }
            }

            // Imported geometry
            {
                // Reuse old imported geometry objects to keep references up to date
                var oldLookup = new Dictionary<ImportedGeometry.UniqueIDType, ImportedGeometry>();
                foreach (ImportedGeometry oldImportedGeometry in oldSettings.ImportedGeometries)
                    oldLookup.Add(oldImportedGeometry.UniqueID, oldImportedGeometry);
                for (int i = 0; i < newSettings.ImportedGeometries.Count; ++i)
                {
                    ImportedGeometry newImportedGeometry = newSettings.ImportedGeometries[i];
                    ImportedGeometry oldImportedGeometry;
                    if (oldLookup.TryGetValue(newImportedGeometry.UniqueID, out oldImportedGeometry))
                    {
                        oldImportedGeometry.Assign(newImportedGeometry);
                        newSettings.ImportedGeometries[i] = oldImportedGeometry;
                        oldLookup.Remove(oldImportedGeometry.UniqueID); // The same object shouldn't be matched multiple times.
                    }
                }

                // Reset imported geometry objects if any objects are now missing
                if (oldLookup.Count != 0)
                    foreach (var room in ExistingRooms)
                        foreach (var instance in room.Objects.OfType<ImportedGeometryInstance>())
                            if (instance.Model != null && oldLookup.ContainsKey(instance.Model.UniqueID))
                            {
                                instance.Model = null;
                                objectChangedNotification(instance);
                            }
            }

            // Level texture
            {
                // Reuse old level texture objects to keep references up to date
                var oldLookup = new Dictionary<LevelTexture.UniqueIDType, LevelTexture>();
                foreach (LevelTexture oldLevelTexture in oldSettings.Textures)
                    oldLookup.Add(oldLevelTexture.UniqueID, oldLevelTexture);
                for (int i = 0; i < newSettings.Textures.Count; ++i)
                {
                    LevelTexture newLevelTexture = newSettings.Textures[i];
                    LevelTexture oldLevelTexture;
                    if (oldLookup.TryGetValue(newLevelTexture.UniqueID, out oldLevelTexture))
                    {
                        oldLevelTexture.Assign(newLevelTexture);
                        newSettings.Textures[i] = oldLevelTexture;
                        oldLookup.Remove(oldLevelTexture.UniqueID); // The same object shouldn't be matched multiple times.
                    }
                }

                // Reset level texture objects if any objects are now missing
                if (oldLookup.Count != 0)
                    foreach (Room room in RemoveTextures(texture => oldLookup.ContainsKey(texture.UniqueID)))
                        roomChangedNotification?.Invoke(room);
            }
        }
        public void ApplyNewLevelSettings(LevelSettings newSettings) => ApplyNewLevelSettings(newSettings, s => { });

        public List<PositionBasedObjectInstance> GetAllObjects()
        {
            var result = new List<PositionBasedObjectInstance>();
            ExistingRooms.ForEach(r => result.AddRange(r.Objects));
            return result;
        }

        public HashSet<string> GetAllLuaNames()
        {
            var result = new HashSet<string>(GetAllObjects().OfType<IHasLuaName>().Select(o => o.LuaName).Where(n => !string.IsNullOrEmpty(n)));
            return result;
        }

        public bool IsNG => Settings?.GameVersion.IsNG() ?? false;

        public bool IsTombEngine => Settings?.GameVersion == TRVersion.Game.TombEngine;

        public bool IsTRX => Settings?.GameVersion.IsTRX() ?? false;
    }
}
