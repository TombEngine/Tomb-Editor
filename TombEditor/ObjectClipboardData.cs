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

        /// <summary>
        /// Creates the object of the clipboard, or a group when it holds several, and takes the imported geometry and the event sets that it needs over into the level. What that changes in
        /// the level is an undo step, so open a step around it and the placement of the object.
        /// </summary>
        /// <param name="editor">The editor whose level gets the object.</param>
        /// <param name="mergeSettings">Whether the level takes over what the object needs; <see langword="false"/> only looks at what the clipboard holds.</param>
        public ObjectInstance MergeGetSingleObject(Editor editor, bool mergeSettings = true)
        {
            var newLevelSettings = editor.Level.Settings.Clone();
            var loadedObjects = CreateObjects(editor.Level);

            if (loadedObjects.Objects.Count == 0)
                return null;

            // The copy of the settings shares the list of the event sets with the level.
            if (!mergeSettings)
                newLevelSettings.VolumeEventSets = [.. newLevelSettings.VolumeEventSets];

            var eventSets = mergeSettings && loadedObjects.Objects.OfType<VolumeInstance>().Any() ? EventSetsSnapshot.Capture(editor.Level) : null;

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

            if (mergeSettings)
            {
                editor.UndoManager.UpdateLevelSettingsWithUndo(newLevelSettings);

                if (eventSets is not null)
                    editor.UndoManager.PushEventSetsChanged(eventSets);
            }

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
            ResetUnusableScriptId(editor, obj);
            ResetCollidingLuaName(editor, obj);
        }

        // A pasted object is new in the level: it brings no ID that another object has, and none that the game does not use.
        private static void ResetUnusableScriptId(Editor editor, ObjectInstance obj)
        {
            if (obj is not IHasScriptID scriptObject || !scriptObject.ScriptId.HasValue)
                return;

            if (!editor.Level.Settings.Engine.Objects.HasScriptIds || editor.Level.GlobalScriptingIdsTable[(int)scriptObject.ScriptId.Value] != null)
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
