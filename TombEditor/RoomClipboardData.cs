using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using TombEditor.Documents;
using TombEditor.Navigation;
using TombEditor.Triggers;
using TombLib;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;

namespace TombEditor
{
    public class RoomClipboardData : IClipboardData<RoomClipboardData>
    {
        public struct ContourLine
        {
            public float StartX;
            public float StartY;
            public float EndX;
            public float EndY;
            public Vector2 Start => new Vector2(StartX, StartY);
            public Vector2 End => new Vector2(EndX, EndY);
        }

        private readonly byte[] _data;
        private readonly List<ContourLine> _contourLines;
        private readonly Vector2 _dropPosition;
        private readonly string _levelPath;

        /// <summary>Takes a copy of rooms.</summary>
        /// <param name="level">The level of the rooms.</param>
        /// <param name="rooms">The rooms.</param>
        /// <param name="dropPosition">The place on the map where the copy is held, in sectors.</param>
        public RoomClipboardData(Level level, IReadOnlyList<Room> rooms, Vector2 dropPosition)
        {
            _dropPosition = dropPosition;

            // Collect contour lines
            _contourLines = new List<ContourLine>();
            foreach (Room room in rooms)
                for (int z = 1; z < room.NumZSectors; ++z)
                    for (int x = 1; x < room.NumXSectors; ++x)
                    {
                        Sector thisSector = room.Sectors[x, z];
                        Sector aboveSector = room.Sectors[x, z - 1];
                        Sector leftSector = room.Sectors[x - 1, z];
                        if (aboveSector.IsAnyWall != thisSector.IsAnyWall)
                            _contourLines.Add(new ContourLine
                            {
                                StartX = x + room.Position.X, StartY = z + room.Position.Z,
                                EndX = x + room.Position.X + 1, EndY = z + room.Position.Z
                            });
                        if (leftSector.IsAnyWall != thisSector.IsAnyWall)
                            _contourLines.Add(new ContourLine
                            {
                                StartX = x + room.Position.X, StartY = z + room.Position.Z,
                                EndX = x + room.Position.X, EndY = z + room.Position.Z + 1
                            });
                    }

            // Write data
            _levelPath = level.Settings.LevelFilePath ?? "";
            using (var stream = new MemoryStream())
            {
                var writer = new BinaryWriterEx(stream);
                Prj2Writer.SaveToPrj2(stream, level, new Prj2Writer.Filter
                {
                    RoomPredicate = room => rooms.Contains(room)
                });
                _data = stream.ToArray();
            }
        }

        /// <summary>Takes a copy of rooms, which is held in their middle.</summary>
        /// <param name="level">The level of the rooms.</param>
        /// <param name="rooms">The rooms.</param>
        public RoomClipboardData(Level level, IReadOnlyList<Room> rooms)
            : this(level, rooms, rooms.Aggregate(
                RectangleInt2.MaxMin,
                (area, room) => room.WorldArea.Union(area),
                area => area.GetMid()))
        { }

        private RoomClipboardData(string levelPath, Vector2 dropPosition, List<ContourLine> contourLines, byte[] data)
        {
            _levelPath = levelPath;
            _dropPosition = dropPosition;
            _contourLines = contourLines;
            _data = data;
        }

        /// <inheritdoc/>
        public static RoomClipboardData Read(BinaryReader reader)
        {
            string levelPath = reader.ReadString();
            var dropPosition = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            var contourLines = new List<ContourLine>();
            int contourLineCount = reader.ReadInt32();

            for (int i = 0; i < contourLineCount; i++)
            {
                contourLines.Add(new ContourLine
                {
                    StartX = reader.ReadSingle(), StartY = reader.ReadSingle(),
                    EndX = reader.ReadSingle(), EndY = reader.ReadSingle()
                });
            }

            return new RoomClipboardData(levelPath, dropPosition, contourLines, ClipboardHelper.ReadByteArray(reader));
        }

        /// <inheritdoc/>
        public void Write(BinaryWriter writer)
        {
            writer.Write(_levelPath);
            writer.Write(_dropPosition.X);
            writer.Write(_dropPosition.Y);
            writer.Write(_contourLines.Count);

            foreach (ContourLine line in _contourLines)
            {
                writer.Write(line.StartX);
                writer.Write(line.StartY);
                writer.Write(line.EndX);
                writer.Write(line.EndY);
            }

            ClipboardHelper.WriteByteArray(writer, _data);
        }

        public IReadOnlyList<ContourLine> ContourLines => _contourLines;

        public Vector2 DropPosition => _dropPosition;

        public Level CreateLevel()
        {
            using (var stream = new MemoryStream(_data, false))
            {
                Level level = Prj2Loader.LoadFromPrj2(_levelPath, stream, new ProgressReporterSimple(),new CancellationToken(false),
                    new Prj2Loader.Settings { IgnoreWads = true });
                return level;
            }
        }

#nullable enable
        /// <summary>Adds copies of the rooms to a level, with the textures, the imported geometry and the event sets that they need, as one undo step.</summary>
        /// <param name="target">The level that gets the rooms.</param>
        /// <param name="history">The undo history of the level.</param>
        /// <param name="document">The document of the level, which announces the rooms.</param>
        /// <param name="navigation">Selects the rooms.</param>
        /// <param name="offset">How far the rooms are moved from where they were copied, in sectors.</param>
        /// <param name="hasUnknownData">Whether a newer version copied something with the rooms that this one does not know, which the new rooms are without.</param>
        /// <returns>What had to be repaired in rooms that an older version copied (<see cref="Level.RepairMessage"/>), or <see langword="null"/>.</returns>
        public string? MergeInto(Level target, EditorUndoManager history, ILevelDocument document, RoomNavigation navigation, VectorInt2 offset, out bool hasUnknownData)
        {
            using var step = history.BeginNamedStep(history.Bridge.Texts.Get("StepRooms"));
            using var undo = new RoomStructureUndoInstance(history, []);

            var level = CreateLevel();
            var newRooms = level.ExistingRooms;

            hasUnknownData = level.Settings.HasUnknownData;

            if (!target.Settings.Engine.Objects.HasVolumes)
            {
                foreach (Room room in newRooms)
                {
                    foreach (VolumeInstance volume in room.Volumes.ToList())
                        _ = room.RemoveObject(level, volume);
                }
            }

            List<VolumeInstance> volumes = [.. newRooms.SelectMany(room => room.Objects.OfType<VolumeInstance>())];
            var eventSets = volumes.Count > 0 ? EventSetsSnapshot.Capture(target) : null;

            foreach (Room room in newRooms)
            {
                room.Name += " (Copy)";
                room.Position += new VectorInt3(offset.X, 0, offset.Y);
            }

            PastedEventSets.Fit(target.Settings.VolumeEventSets, volumes);

            CopiedFilePaths.KeepFiles(level.Settings, target.Settings);

            // The rooms are undone first and redone last, because they use what the settings hold.
            target.MergeFrom(level, true, newSettings => history.UpdateLevelSettingsWithUndo(newSettings));

            if (eventSets is not null)
                history.PushEventSetsChanged(eventSets);

            document.AnnounceRoomListChange();
            navigation.SelectRoomsAndResetCamera(newRooms);

            // Refresh script IDs for all pasted objects
            if (target.Settings.Engine.Objects.HasLuaNames)
                newRooms.SelectMany(r => r.Objects.OfType<IHasLuaName>().Where(ob => ob.SupportsLuaName())).ToList().ForEach(i => i.AllocateNewLuaName());
            if (target.Settings.Engine.Objects.HasScriptIds)
                newRooms.ForEach(r => r.Objects.Where(ob => ob is PositionAndScriptBasedObjectInstance).ToList().ForEach(i => ((PositionAndScriptBasedObjectInstance)i).AllocateNewScriptId()));

            undo.Push();
            return level.RepairMessage;
        }
#nullable restore
    }
}
