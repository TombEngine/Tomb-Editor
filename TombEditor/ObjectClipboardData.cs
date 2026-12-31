using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombEditor.Triggers;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombEditor
{
    public class ObjectClipboardData : IClipboardData<ObjectClipboardData>
    {
        private readonly byte[] _data;
        private readonly string _levelPath;

        // The numbers of the objects that copied triggers point at hold only in the run of the program that made the copy.
        private static readonly long s_thisRun = Random.Shared.NextInt64();
        private readonly long _run;

        /// <summary>Takes a copy of an object, or of the objects of a group.</summary>
        /// <param name="level">The level of the object.</param>
        /// <param name="selected">The object or the group.</param>
        public ObjectClipboardData(Level level, ObjectInstance selected)
        {
            // Write data
            _levelPath = level.Settings.LevelFilePath ?? "";
            _run = s_thisRun;
            using (var stream = new MemoryStream())
            {
                var writer = new BinaryWriterEx(stream);
                var objectInstances = new List<ObjectInstance>();

                if (selected is ObjectGroup og)
                    objectInstances.AddRange(og);
                else
                    objectInstances.Add(selected);

                Prj2Writer.SaveToPrj2OnlyObjects(stream, level, objectInstances);
                _data = stream.ToArray();
            }
        }

        private ObjectClipboardData(string levelPath, byte[] data, long run)
        {
            _run = run;
            _levelPath = levelPath;
            _data = data;
        }

        /// <inheritdoc/>
        public static ObjectClipboardData Read(BinaryReader reader)
        {
            string levelPath = reader.ReadString();
            byte[] data = ClipboardHelper.ReadByteArray(reader);

            return new ObjectClipboardData(levelPath, data, reader.ReadInt64());
        }

        /// <inheritdoc/>
        public void Write(BinaryWriter writer)
        {
            writer.Write(_levelPath);
            ClipboardHelper.WriteByteArray(writer, _data);
            writer.Write(_run);
        }

        public Prj2Loader.LoadedObjects CreateObjects(Level level)
        {
            using (var stream = new MemoryStream(_data, false))
            {
                var loadedObjects = Prj2Loader.LoadFromPrj2OnlyObjects(_levelPath, level, stream,
                    new Prj2Loader.Settings { IgnoreTextures = true, IgnoreWads = true, IgnoreObjectLinks = _run != s_thisRun });
                return loadedObjects;
            }
        }

        /// <summary>
        /// Creates the object of the clipboard, or a group when it holds several, and takes the imported geometry and the event sets that it needs over into the level. What that changes in
        /// the level is an undo step, so open a step around it and the placement of the object. Volumes are left out where the game of the level has none.
        /// </summary>
        /// <param name="level">The level that gets the object.</param>
        /// <param name="history">The undo history of the level.</param>
        /// <param name="flybySequence">The sequence that pasted flyby cameras join.</param>
        /// <param name="mergeSettings">Whether the level takes over what the object needs; <see langword="false"/> only looks at what the clipboard holds.</param>
        public ObjectInstance MergeGetSingleObject(Level level, EditorUndoManager history, ushort flybySequence, bool mergeSettings = true)
        {
            var newLevelSettings = level.Settings.Clone();
            var loadedObjects = CreateObjects(level);

            if (!level.Settings.Engine.Objects.HasVolumes)
                loadedObjects.Objects.RemoveAll(static instance => instance is VolumeInstance);

            if (loadedObjects.Objects.Count == 0)
                return null;

            // The copy of the settings shares the list of the event sets with the level.
            if (!mergeSettings)
                newLevelSettings.VolumeEventSets = [.. newLevelSettings.VolumeEventSets];

            var eventSets = mergeSettings && loadedObjects.Objects.OfType<VolumeInstance>().Any() ? EventSetsSnapshot.Capture(level) : null;

            PastedEventSets.Fit(level.Settings.VolumeEventSets, loadedObjects.Objects.OfType<VolumeInstance>());

            // The models of the level itself, so that a pasted object shows the one that the level has.
            newLevelSettings.ImportedGeometries = [.. level.Settings.ImportedGeometries];

            // A copy of an older version has the game folder and the engine of a new level, so the paths that name them stay as they are.
            if (loadedObjects.Settings.GameDirectory == new LevelSettings().GameDirectory)
            {
                loadedObjects.Settings.GameDirectory = level.Settings.GetVariable(VariableType.GameDirectory);
                loadedObjects.Settings.GameVersion = level.Settings.GameVersion;
            }

            CopiedFilePaths.KeepFiles(loadedObjects.Settings, newLevelSettings);

            var unpackedObjects = loadedObjects.Objects.Select(obj =>
            {
                obj.CopyDependentLevelSettings(
                    new CopyDependentLevelSettingsArgs(null, newLevelSettings, loadedObjects.Settings, true));

                ResolveIdentifierCollisions(level, obj);

                return obj;
            })
            .ToList();

            FlybyPasteNumbering.ContinueSequence(level, flybySequence, unpackedObjects.OfType<FlybyCameraInstance>());

            if (mergeSettings)
            {
                history.UpdateLevelSettingsWithUndo(newLevelSettings);

                if (eventSets is not null)
                    history.PushEventSetsChanged(eventSets);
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

        private static void ResolveIdentifierCollisions(Level level, ObjectInstance obj)
        {
            ResetUnusableScriptId(level, obj);
            ResetCollidingLuaName(level, obj);
        }

        // A pasted object is new in the level: it brings no ID that another object has, and none that the game does not use.
        private static void ResetUnusableScriptId(Level level, ObjectInstance obj)
        {
            if (obj is not IHasScriptID scriptObject || !scriptObject.ScriptId.HasValue)
                return;

            if (!level.Settings.Engine.Objects.HasScriptIds || level.GlobalScriptingIdsTable[(int)scriptObject.ScriptId.Value] != null)
                scriptObject.ScriptId = null;
        }

        private static void ResetCollidingLuaName(Level level, ObjectInstance obj)
        {
            if (obj is not IHasLuaName luaObject || string.IsNullOrEmpty(luaObject.LuaName))
                return;

            if (level.GetAllObjects().OfType<IHasLuaName>().Any(existingObject => existingObject.LuaName == luaObject.LuaName))
                luaObject.LuaName = string.Empty;
        }
    }
}
