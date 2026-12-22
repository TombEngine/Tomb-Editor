using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombEditor
{
    public class ObjectClipboardData : IClipboardData<ObjectClipboardData>
    {
        private readonly byte[] _data;
        private readonly string _levelPath;

        public ObjectClipboardData(Editor editor)
        {
            // Write data
            _levelPath = editor.Level.Settings.LevelFilePath ?? "";
            using (var stream = new MemoryStream())
            {
                var writer = new BinaryWriterEx(stream);
                var objectInstances = new List<ObjectInstance>();

                if (editor.SelectedObject is ObjectGroup)
                {
                    var og = (ObjectGroup)editor.SelectedObject;
                    objectInstances.AddRange(og);
                }
                else
                    objectInstances.Add(editor.SelectedObject);

                Prj2Writer.SaveToPrj2OnlyObjects(stream, editor.Level, objectInstances);
                _data = stream.ToArray();
            }
        }

        private ObjectClipboardData(string levelPath, byte[] data)
        {
            _levelPath = levelPath;
            _data = data;
        }

        /// <inheritdoc/>
        public static ObjectClipboardData Read(BinaryReader reader)
        {
            string levelPath = reader.ReadString();

            return new ObjectClipboardData(levelPath, ClipboardHelper.ReadByteArray(reader));
        }

        /// <inheritdoc/>
        public void Write(BinaryWriter writer)
        {
            writer.Write(_levelPath);
            ClipboardHelper.WriteByteArray(writer, _data);
        }

        public Prj2Loader.LoadedObjects CreateObjects(Level level)
        {
            using (var stream = new MemoryStream(_data, false))
            {
                var loadedObjects = Prj2Loader.LoadFromPrj2OnlyObjects(_levelPath, level, stream,
                    new Prj2Loader.Settings { IgnoreTextures = true, IgnoreWads = true });
                return loadedObjects;
            }
        }

        public ObjectInstance MergeGetSingleObject(Editor editor)
        {
            var newLevelSettings = editor.Level.Settings.Clone();
            var loadedObjects = CreateObjects(editor.Level);

            if (loadedObjects.Objects.Count == 0)
                return null;

            var unpackedObjects = loadedObjects.Objects.Select(obj =>
            {
                obj.CopyDependentLevelSettings(
                    new Room.CopyDependentLevelSettingsArgs(null, newLevelSettings, loadedObjects.Settings, true));

                ResolveIdentifierCollisions(editor, obj);

                if (obj is VolumeInstance)
                {
                    var vol = obj as VolumeInstance;
                    var existingEvent = editor.Level.Settings.VolumeEventSets.FirstOrDefault(e => e.Equals(vol.EventSet));
                    if (existingEvent != null)
                        vol.EventSet = existingEvent;
                }

                return obj;
            })
            .ToList();

            // The pasted cameras join the sequence that the flyby timeline shows, or sequence 0 when it shows none.
            FlybyPasteNumbering.ContinueSequence(editor.Level, editor.SelectedFlybySequence ?? 0, unpackedObjects.OfType<FlybyCameraInstance>());

            editor.UpdateLevelSettings(newLevelSettings);

            if (unpackedObjects.Count == 0)
                return null;
            else if (unpackedObjects.Count == 1)
                return unpackedObjects.FirstOrDefault();
            else
            {
                var unpackedChildren = unpackedObjects.OfType<PositionBasedObjectInstance>().ToList();
                return new ObjectGroup(unpackedChildren);
            }
        }

        private static void ResolveIdentifierCollisions(Editor editor, ObjectInstance obj)
        {
            ResetCollidingScriptId(editor, obj);
            ResetCollidingLuaName(editor, obj);
        }

        private static void ResetCollidingScriptId(Editor editor, ObjectInstance obj)
        {
            if (obj is not IHasScriptID scriptObject || !scriptObject.ScriptId.HasValue)
                return;

            if (editor.Level.GlobalScriptingIdsTable[(int)scriptObject.ScriptId.Value] != null)
                scriptObject.ScriptId = null;
        }

        private static void ResetCollidingLuaName(Editor editor, ObjectInstance obj)
        {
            if (obj is not IHasLuaName luaObject || string.IsNullOrEmpty(luaObject.LuaName))
                return;

            if (editor.Level.GetAllObjects().OfType<IHasLuaName>().Any(existingObject => existingObject.LuaName == luaObject.LuaName))
                luaObject.LuaName = string.Empty;
        }
    }
}
