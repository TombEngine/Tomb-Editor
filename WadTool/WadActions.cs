#nullable enable

using LevelFileDialog = TombLib.WPF.Services.LevelFileDialog;
using Microsoft.Win32;
using Nickelony.Toolkit.MessageBox;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Serialization;
using TombLib;
using TombLib.GeometryIO;
using TombLib.GeometryIO.Importers;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.Wad;
using TombLib.Wad.AnimationFiles;
using TombLib.Wad.Catalog;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.ViewModels;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.Dialogs.LuaProperties;
using WadTool.Features.Dialogs.NewWad2;
using WadTool.Features.Dialogs.SkeletonEditor;
using WadTool.Features.Dialogs.SpriteSequenceEditor;
using WadTool.Features.Dialogs.StaticEditor;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Settings;

namespace WadTool
{
    public static class WadActions
    {
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();

        public static void LoadWad(WadToolClass tool, WadToolSettingsSession settings, INotificationService notifications, IWindowOwner owner, bool destination, string fileName)
        {
            bool isWad2 = Path.GetExtension(fileName).ToLower() == ".wad2";

            // Load the WAD/Wad2
            Wad2 newWad = null;
            try
            {
                newWad = Wad2.ImportFromFile(fileName, true, new GraphicalDialogHandler(owner), settings.Configuration.Tool_AllowTRNGDecryption);

                if (newWad.HasUnknownData)
                {
                    notifications.Notify("Loaded wad2 is of newer version.\nSome data was lost. Don't save this wad2 and use newest version of Wad Tool.", PopupType.Warning);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception exc)
            {
                logger.Info(exc, "Unable to load " + (destination ? "destination" : "source") + " file from '" + fileName + "'.");
                notifications.Notify("Loading the file failed! \n" + exc.Message, PopupType.Error);
                return;
            }

            // Set wad
            if (destination)
            {
                tool.DestinationWad = newWad;
                tool.ToggleUnsavedChanges(false);
                settings.AddRecentFile(fileName);
            }
            else
            {
                if (!isWad2)
                {
                    newWad.FileName = fileName;  // Keep original path only for source old wad, as it's not saveable
                }

                tool.SourceWad = newWad;
            }
        }

        public static void LoadWadOpenFileDialog(WadToolClass tool, WadToolSettingsSession settings, INotificationService notifications, IWindowOwner owner, bool destination, IWadToolDialogs dialogs = null)
        {
            // Ask for the file: through the dialogs of the program when the caller has them, so a test can answer
            string previousFilePath = destination ? tool.DestinationWad?.FileName : tool.SourceWad?.FileName;
            string path = dialogs is null
                ? WadFilePicker.PickWadToOpen(owner, previousFilePath, destination)
                : dialogs.PickWadToOpen(previousFilePath, destination);

            if (path is null)
                return;

            LoadWad(tool, settings, notifications, owner, destination, path);
        }

        public static bool SaveWad(WadToolClass tool, WadToolSettingsSession settings, INotificationService notifications, IWindowOwner owner, Wad2 wadToSave, bool ask, IWadToolDialogs dialogs = null)
        {
            if (wadToSave is null)
            {
                notifications.Notify("You have no wad opened. Nothing to save.", PopupType.Warning);
                return false;
            }

            // Figure out the output path
            string outPath = wadToSave.FileName;
            if (!string.IsNullOrWhiteSpace(wadToSave.FileName))
            {
                try
                {
                    outPath = Path.ChangeExtension(outPath, "wad2");
                }
                catch
                {
                    // ignored
                }
            }


            // Ask about it
            if (ask || string.IsNullOrWhiteSpace(outPath))
            {
                string pickedPath = dialogs is null ? WadFilePicker.PickWadToSave(owner, outPath) : dialogs.PickWadToSave(outPath);

                if (pickedPath is null)
                    return false;

                outPath = pickedPath;
            }

            // Save the wad2
            try
            {
                wadToSave.Timestamp = DateTime.Now;
                Wad2Writer.SaveToFile(wadToSave, outPath);

                // Immediately reload new wad, if it wasn't saved before (new or imported)
                if (wadToSave.FileName is null)
                {
                    LoadWad(tool, settings, notifications, owner, true, outPath);
                }

                // Update last actual filename and call global event to update UI etc
                wadToSave.FileName = outPath;
                tool.ToggleUnsavedChanges(false);

                // Update recent files
                if (tool.DestinationWad.FileName != outPath)
                {
                    settings.AddRecentFile(outPath);
                }
            }
            catch (Exception exc)
            {
                logger.Warn(exc, "Unable to save to '" + outPath + "'");
                notifications.Notify("Unable to save to '" + outPath + "'.   " + exc, PopupType.Error);
                return false;
            }

            return true;
        }

        public static void CreateNewWad(WadToolClass tool, IWindowOwner owner)
        {
            var viewModel = new NewWad2WindowViewModel();
            DialogHost.Show(viewModel, owner);

            if (viewModel.DialogResult != true)
                return;

            tool.DestinationWad = new Wad2 { GameVersion = viewModel.SelectedGameVersion };
            tool.ToggleUnsavedChanges(false);
        }

        public static bool LoadReferenceLevel(WadToolClass tool, Configuration configuration, IWindowOwner owner, string path = null)
        {
            if (string.IsNullOrEmpty(path))
            {
                path = LevelFileDialog.BrowseFile(owner, null, null, "Open Tomb Editor reference level", LevelSettings.FileFormatsLevel, null, false);
            }

            if (string.IsNullOrEmpty(path))
                return false;

            tool.ReferenceLevel = Prj2Loader.LoadFromPrj2(path, null, CancellationToken.None, new Prj2Loader.Settings { IgnoreTextures = true, IgnoreWads = true });

            if (tool.ReferenceLevel is not null)
            {
                configuration.Tool_ReferenceProject = path;
                return true;
            }
            else
            {
                return false;
            }
        }

        public static void UnloadReferenceLevel(WadToolClass tool, Configuration configuration)
        {
            tool.ReferenceLevel = null;
            configuration.Tool_ReferenceProject = string.Empty;
        }

        public static IWadObjectId? ChangeSlot(WadToolClass tool, INotificationService notifications, IWadToolDialogs dialogs, Action beforeChange)
        {
            if (tool.MainSelection?.WadArea == WadArea.Source)
                return null;

            Wad2 wad = tool.GetWad(tool.MainSelection?.WadArea);
            IWadObject wadObject = wad?.TryGet(tool.MainSelection?.Id);
            if (wad is null || wadObject is null)
            {
                notifications.Notify("You must have an object selected", PopupType.Error);
                return null;
            }

            // Ask for the new slot
            var newId = dialogs.PickSlot(tool.DestinationWad, wadObject.Id, null, null);

            if (newId is null)
                return null;

            if (newId == wadObject.Id)
                return null;

            if (wad.Contains(newId))
            {
                notifications.Notify("The slot " + newId.ToString(wad.GameVersion) + " is already occupied.", PopupType.Error);
                return null;
            }

            // The user has answered: from here the wad changes (the caller starts the record of the step here).
            beforeChange();

            wad.AssignNewId(wadObject.Id, newId);
            tool.WadChanged(tool.MainSelection.Value.WadArea);
            return newId;
        }

        public static Wad2 ConvertWad2ToTombEngine(WadToolClass tool, IWindowOwner owner, Wad2 src)
        {
            Wad2 dest = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
            Wad2 referenceWad = Wad2Loader.LoadFromFile(TombEngineConverter.ReferenceWadPath, true);

            foreach (var moveable in src.Moveables)
            {
                var compatibleSlots = TrCatalog.GetMoveableTombEngineSlots(src.GameVersion, moveable.Key.TypeId);
                if (compatibleSlots.Count == 0)
                    continue;

                var newId = new WadMoveableId(compatibleSlots[0]);

                WadMoveable mov;
                if (newId.TypeId == 0) // Copy Lara object directly from reference wad.
                {
                    mov = referenceWad.Moveables[new WadMoveableId(0)].Clone();
                }
                else
                {
                    mov = moveable.Value.Clone();
                    mov.ConvertMoveable(src.GameVersion, referenceWad);
                }

                dest.Add(newId, mov);
            }

            foreach (var sequence in src.SpriteSequences)
            {
                uint? compatibleSlot = TrCatalog.GetSpriteSequenceTombEngineSlot(src.GameVersion, sequence.Key.TypeId);
                if (!compatibleSlot.HasValue)
                    continue;

                var newId = new WadSpriteSequenceId(compatibleSlot.Value);

                dest.Add(newId, sequence.Value);
            }

            foreach (var staticObject in src.Statics)
                dest.Add(staticObject.Key, staticObject.Value);

            return dest;
        }

        /// <summary>The wad with the compatible character object that a copy into a wad of the newer engine offers; a test points it at a file of its own.</summary>
        internal static string ReferenceWadPath { get; set; } = TombEngineConverter.ReferenceWadPath;

        public static List<IWadObjectId>? CopyObject(
            WadToolClass tool,
            Configuration configuration,
            INotificationService notifications,
            List<IWadObjectId> objectIdsToMove,
            bool alwaysChooseId,
            IWadToolDialogs dialogs,
            Action beforeChange)
        {
            // The record of the step starts at the first change of the wad, and every question of the copy is asked before it: a replaced slot is only noted
            // here, and the wad loses it when the last answer is in.
            bool started = false;

            void StartChange()
            {
                if (started)
                    return;

                started = true;
                beforeChange();
            }

            Wad2 sourceWad = tool.SourceWad;
            Wad2 destinationWad = tool.DestinationWad;

            if (destinationWad is null || sourceWad is null || objectIdsToMove.Count == 0)
            {
                notifications.Notify("You must have two wads loaded and at least one source object selected.", PopupType.Error);
                return null;
            }

            var listInProgress = new List<uint>();
            var pendingRemovals = new List<IWadObjectId>();

            bool IsTaken(IWadObjectId id) => destinationWad.Contains(id) && !pendingRemovals.Contains(id);

            // Figure out the new ids if there are any id collisions
            var newIds = objectIdsToMove.ToArray();
            var allowedMoveableSlots = new Dictionary<int, HashSet<uint>>();

            // If destination is TombEngine, try to remap object IDs
            if (sourceWad.GameVersion != TRVersion.Game.TombEngine && destinationWad.GameVersion == TRVersion.Game.TombEngine)
            {
                for (int i = 0; i < objectIdsToMove.Count; ++i)
                {
                    var objectId = objectIdsToMove[i];
                    if (objectId is WadMoveableId)
                    {
                        var moveableId = (WadMoveableId)objectId;

                        var compatibleSlots = TrCatalog.GetMoveableTombEngineSlots(sourceWad.GameVersion, moveableId.TypeId);
                        if (compatibleSlots.Count == 0)
                            continue;

                        var allowedSlots = new HashSet<uint>(compatibleSlots);

                        if (allowedSlots.Count == 0)
                            continue;

                        allowedMoveableSlots[i] = allowedSlots;

                        newIds[i] = new WadMoveableId(allowedSlots.First());
                    }
                }
            }

            for (int i = 0; i < objectIdsToMove.Count; ++i)
            {
                if (!sourceWad.Contains(objectIdsToMove[i]))
                    continue;

                var mustChooseCompatibleMoveableSlot = newIds[i] is WadMoveableId &&
                    allowedMoveableSlots.TryGetValue(i, out var filteredSlots) &&
                    filteredSlots.Count > 1;

                if (!alwaysChooseId && !mustChooseCompatibleMoveableSlot)
                {
                    if (!IsTaken(newIds[i]))
                    {
                        if (!newIds.Take(i).Contains(newIds[i])) // There also must not be collisions with the other custom assigned ids.
                            continue;
                    }
                }

                bool askConfirm = !alwaysChooseId && !mustChooseCompatibleMoveableSlot;

                // Ask for the new slot
                do
                {
                    MessageBoxOutcome dialogResult;
                    if (askConfirm)
                    {
                        string question = "The id " + newIds[i].ToString(destinationWad.GameVersion) + " is already occupied in the destination wad.\n" +
                                          "Do you want to replace it (Yes) or to select another Id (No)?";

                        dialogResult = dialogs.AskReplaceOccupiedSlot(question);
                    }
                    else
                    {
                        dialogResult = MessageBoxOutcome.No;
                    }

                    // From this time, always ask for confirm
                    askConfirm = true;

                    if (dialogResult == MessageBoxOutcome.Cancel)
                    {
                        return null;
                    }
                    else if (dialogResult == MessageBoxOutcome.No)
                    {
                        IEnumerable<uint>? allowedSlots = null;
                        if (newIds[i] is WadMoveableId && allowedMoveableSlots.TryGetValue(i, out filteredSlots))
                            allowedSlots = filteredSlots;

                        var chosenId = dialogs.PickSlot(destinationWad, newIds[i], listInProgress, allowedSlots);

                        if (chosenId is null)
                            return null;

                        if (IsTaken(chosenId))
                            pendingRemovals.Add(chosenId);

                        newIds[i] = chosenId;

                        if (chosenId is WadStaticId staticId)
                            listInProgress.Add(staticId.TypeId);
                        else if (chosenId is WadMoveableId moveableId)
                            listInProgress.Add(moveableId.TypeId);
                        else if (chosenId is WadSpriteSequenceId sequenceId)
                            listInProgress.Add(sequenceId.TypeId);

                        break;
                    }
                    else
                    {
                        if (IsTaken(newIds[i]))
                            pendingRemovals.Add(newIds[i]);

                        break;
                    }
                } while (IsTaken(newIds[i]) || newIds.Take(i).Contains(newIds[i])); // There also must not be collisions with the other custom assigned ids.
            }

            // The conversion to the newer engine asks about the incompatible character object once, and needs the reference wad for it: both come before the first change.
            Wad2? referenceWad = null;
            var useReferenceLara = new HashSet<int>();

            if (destinationWad.GameVersion == TRVersion.Game.TombEngine && sourceWad.GameVersion != TRVersion.Game.TombEngine)
            {
                for (int i = 0; i < objectIdsToMove.Count; ++i)
                {
                    if (sourceWad.TryGet(objectIdsToMove[i]) is not WadMoveable legacy)
                        continue;

                    referenceWad ??= File.Exists(ReferenceWadPath) ? Wad2Loader.LoadFromFile(ReferenceWadPath, true) : new Wad2();

                    if (legacy.Id.TypeId != 0)
                        continue;

                    if (!referenceWad.Moveables.ContainsKey(legacy.Id))
                        dialogs.WarnReferenceWadMissing();
                    else if (dialogs.AskReplaceIncompatibleLara())
                        useReferenceLara.Add(i);
                }
            }

            // Every answer is in: from here the wad changes.
            StartChange();

            foreach (var id in pendingRemovals)
                destinationWad.Remove(id);

            var copiedIds = new List<IWadObjectId>();
            bool completed = false;

            // The trees and the previews learn of what changed even when the copy fails halfway: the objects that were copied before the failure are in the wad, and the step holds them.
            try
            {
                // Move objects
                for (int i = 0; i < objectIdsToMove.Count; ++i)
                {
                    var obj = sourceWad.TryGet(objectIdsToMove[i]);
                    if (obj is null)
                        continue;

                    // TEN moveables sometimes need conversion procedures.
                    if (referenceWad is not null && obj is WadMoveable legacyMoveable)
                    {
                        var mov = legacyMoveable.Clone();

                        if (mov.Id.TypeId == 0)
                        {
                            if (useReferenceLara.Contains(i))
                                mov = referenceWad.Moveables[new WadMoveableId(0)].Clone();
                        }
                        else
                        {
                            mov.ConvertMoveable(sourceWad.GameVersion, referenceWad);
                        }

                        obj = mov;
                    }

                    destinationWad.Add(newIds[i], obj);
                    copiedIds.Add(newIds[i]);
                }

                // Optionally consolidate the just-copied objects' textures into shared pages, so
                // textures coming out of legacy/TR files don't pile up as per-object duplicates.
                if (configuration.Tool_AutoConsolidateTexturesOnCopy)
                {
                    var copiedMeshes = WadObjectOperations.GatherObjectMeshes(destinationWad, copiedIds, out _);
                    WadMesh.ConsolidateTextures(copiedMeshes, 0, WadObjectOperations.ConsolidateTexturePageSize);
                }

                completed = true;
            }
            finally
            {
                try
                {
                    tool.WadChanged(WadArea.Destination);
                }
                catch (Exception exception) when (!completed)
                {
                    // The copy failed first, and that is the exception that the caller must see.
                    logger.Warn(exception, "The trees could not be told of a copy that failed halfway.");
                }
            }

            // Indicate that object is copied
            string infoString = (objectIdsToMove.Count == 1 ? "Object" : "Objects") + " successfully copied.";
            notifications.Notify(infoString, PopupType.Info);

            return newIds.ToList();
        }

        public static void EditObject(WadToolClass tool, Configuration configuration, INotificationService notifications, IWindowOwner owner)
        {
            Wad2 wad = tool.GetWad(tool.MainSelection?.WadArea);
            var wadObject = wad?.TryGet(tool.MainSelection?.Id);

            if (wadObject is null || tool.MainSelection?.WadArea == WadArea.Source)
                return;

            if (wad is null)
            {
                notifications.Notify("You must have a wad loaded and an object selected.", PopupType.Error);
                return;
            }

            // Choose behavior
            if (wadObject is WadStatic)
            {
                var staticViewModel = new StaticEditorWindowViewModel(tool, configuration, wad, (WadStatic)wadObject);
                DialogHost.Show(staticViewModel, owner);

                if (staticViewModel.DialogResult != true)
                    return;

                tool.WadChanged(tool.MainSelection.Value.WadArea);
            }
            else if (wadObject is WadMoveable)
            {
                var animViewModel = new AnimationEditorWindowViewModel(tool, configuration, wad, ((WadMoveable)wadObject).Id);
                DialogHost.Show(animViewModel, owner);

                if (animViewModel.DialogResult != true)
                    return;

                tool.WadChanged(tool.MainSelection.Value.WadArea);
            }
            else if (wadObject is WadSpriteSequence)
            {
                var spriteViewModel = new SpriteSequenceEditorWindowViewModel(tool, wad, (WadSpriteSequence)wadObject);
                DialogHost.Show(spriteViewModel, owner);

                if (spriteViewModel.DialogResult != true)
                    return;

                tool.WadChanged(tool.MainSelection.Value.WadArea);
            }
        }

        public static void EditLuaProperties(WadToolClass tool, INotificationService notifications, IWindowOwner owner, IWadObjectId focusObjectId = null)
        {
            if (tool.DestinationWad is null)
            {
                notifications.Notify("No destination wad is loaded.", PopupType.Info);
                return;
            }

            var luaViewModel = new LuaPropertiesWindowViewModel(tool, tool.DestinationWad, focusObjectId);
            DialogHost.Show(luaViewModel, owner);
        }

        public static IWadObjectId? CreateObject(WadToolClass tool, INotificationService notifications, IWadObject initialWadObject, IWadToolDialogs dialogs, Action beforeChange)
        {
            Wad2 destinationWad = tool.DestinationWad;
            if (destinationWad is null)
            {
                notifications.Notify("You must have a destination wad opened.", PopupType.Error);
                return null;
            }

            IWadObjectId result;

            var newId = dialogs.PickSlot(tool.DestinationWad, initialWadObject.Id, null, null);

            if (newId is null)
                return null;

            if (destinationWad.Contains(newId))
            {
                notifications.Notify("The slot " + newId.ToString(destinationWad.GameVersion) + " is already occupied.", PopupType.Error);
                return null;
            }

            // The user has answered: from here the wad changes (the caller starts the record of the step here).
            beforeChange();

            if (initialWadObject is WadMoveable)
            {
                var moveable = initialWadObject as WadMoveable;
                WadBone bone = new WadBone
                {
                    Name = "Root",
                    Mesh = CreateFakeMesh("Root")
                };
                moveable.Bones.Add(bone);
            }

            destinationWad.Add(newId, initialWadObject);
            result = newId;

            tool.WadChanged(WadArea.Destination);
            tool.ToggleUnsavedChanges();

            return result;
        }

        public static WadMesh CreateFakeMesh(string name)
        {
            WadMesh mesh = new WadMesh
            {
                Name = name
            };

            mesh.VertexPositions.Add(new Vector3(-1, 1, 1)); // 0
            mesh.VertexPositions.Add(new Vector3(1, 1, 1)); // 1
            mesh.VertexPositions.Add(new Vector3(1, 1, -1)); // 2
            mesh.VertexPositions.Add(new Vector3(-1, 1, -1)); // 3
            mesh.VertexPositions.Add(new Vector3(-1, -1, 1)); // 4
            mesh.VertexPositions.Add(new Vector3(1, -1, 1)); // 5
            mesh.VertexPositions.Add(new Vector3(1, -1, -1)); // 6
            mesh.VertexPositions.Add(new Vector3(-1, -1, -1)); // 7

            for (int i = 0; i < 8; i++)
                mesh.VertexNormals.Add(Vector3.Zero);

            var texture = new TextureArea();
            var image = ImageC.Magenta;
            texture.Texture = new WadTexture(image);
            texture.TexCoord0 = new Vector2(0, 0);
            texture.TexCoord1 = new Vector2(1, 0);
            texture.TexCoord2 = new Vector2(1, 1);
            texture.TexCoord3 = new Vector2(0, 1);

            mesh.Polys.Add(new WadPolygon
            {
                Index0 = 0,
                Index1 = 1,
                Index2 = 2,
                Index3 = 3,
                Shape = WadPolygonShape.Quad,
                Texture = texture
            });

            mesh.Polys.Add(new WadPolygon
            {
                Index0 = 2,
                Index1 = 1,
                Index2 = 5,
                Index3 = 6,
                Shape = WadPolygonShape.Quad,
                Texture = texture
            });

            mesh.Polys.Add(new WadPolygon
            {
                Index0 = 1,
                Index1 = 0,
                Index2 = 4,
                Index3 = 5,
                Shape = WadPolygonShape.Quad,
                Texture = texture
            });

            mesh.Polys.Add(new WadPolygon
            {
                Index0 = 0,
                Index1 = 3,
                Index2 = 7,
                Index3 = 4,
                Shape = WadPolygonShape.Quad,
                Texture = texture
            });

            mesh.Polys.Add(new WadPolygon
            {
                Index0 = 3,
                Index1 = 2,
                Index2 = 6,
                Index3 = 7,
                Shape = WadPolygonShape.Quad,
                Texture = texture
            });

            mesh.Polys.Add(new WadPolygon
            {
                Index0 = 7,
                Index1 = 6,
                Index2 = 5,
                Index3 = 4,
                Shape = WadPolygonShape.Quad,
                Texture = texture
            });

            return mesh;
        }

        public static bool ExportAnimationToXml(WadMoveable moveable, WadAnimation animation, string fileName)
        {
            try
            {
                if (File.Exists(fileName))
                    File.Delete(fileName);

                // Serialize the animation to XML
                var xmlSerializer = new XmlSerializer(typeof(WadAnimation));
                string xml = "";

                using (var sww = new StringWriter())
                {
                    using (var tw = new XmlTextWriter(sww))
                    {
                        tw.Formatting = Formatting.Indented;
                        tw.Indentation = 4;

                        using (XmlWriter writer = XmlWriter.Create(tw))
                        {
                            xmlSerializer.Serialize(writer, animation);
                            xml = sww.ToString();
                        }
                    }
                }

                // Write XML to file
                using (var writer = new StreamWriter(File.OpenWrite(fileName)))
                {
                    writer.Write(xml);
                }

                return true;
            }
            catch (Exception exc)
            {
                logger.Warn(exc, "'ExportAnimationToXml' failed.");
                return false;
            }
        }

        public static WadAnimation ImportAnimationFromXml(INotificationService notifications, string fileName)
        {
            try
            {
                using var reader = new StreamReader(fileName);
                return AnimationXmlReader.Read(reader);
            }
            catch (Exception exc)
            {
                notifications.Notify("Unknown error while importing animation! Possible reason: not valid XML format.", PopupType.Error);
                logger.Warn(exc, "'ImportAnimationFromXml' failed.");
                return null;
            }
        }

        public static WadAnimation ImportAnimationFromTrw(string fileName, int sourceAnimIndex)
        {
            using var stream = File.OpenRead(fileName);
            var read = TrwAnimationReader.Read(stream, sourceAnimIndex);

            if (read.StateChangesDropped)
                logger.Warn(".trw file has incorrect state changes data block");

            return read.Animation;
        }

        public static WadAnimation ImportAnimationFromModel(Configuration configuration, INotificationService notifications, IWindowOwner owner, int nodeCount, string fileName)
        {
            IOModel tmpModel = null;

            // Import the model
            try
            {
                var viewModel = new GeometryIOSettingsWindowViewModel(
                    IOSettingsPresets.AnimationSettingsPresets,
                    new() { ProcessAnimations = true, ProcessGeometry = false }
                );

                viewModel.SelectPreset(configuration.GeometryIO_LastUsedAnimationPresetName);

                string resultingExtension = Path.GetExtension(fileName).ToLowerInvariant();

                DialogHost.Show(viewModel, owner);

                if (viewModel.DialogResult != true)
                    return null;

                configuration.GeometryIO_LastUsedAnimationPresetName = viewModel.SelectedPreset?.Name;

                var settings = viewModel.GetCurrentSettings();
                var importer = BaseGeometryImporter.CreateForFile(fileName, settings, null);
                tmpModel = importer.ImportFromFile(fileName);

                // We don't support animation importing from custom-written mqo importer yet...
                if (importer is MetasequoiaImporter)
                {
                    notifications.Notify("Metasequoia importer isn't currently supported.", PopupType.Error);
                    return null;
                }

                // If no animations, return null
                if (tmpModel.Animations.Count == 0)
                {
                    notifications.Notify("Selected file has no supported animations!", PopupType.Error);
                    return null;
                }
            }
            catch (Exception ex)
            {
                notifications.Notify("Unknown error while importing animation. \n" + ex?.Message, PopupType.Error);
                logger.Warn(ex, "'ImportAnimationFromModel' failed.");
                return null;
            }

            IOAnimation animToImport;

            if (tmpModel.Animations.Count > 1)
            {
                int? index = TombLib.WPF.Features.Pickers.ComboPickerBox.Show(owner, "Import animation",
                    "Select animation to import:", tmpModel.Animations.Select(o => o.Name).ToList());
                if (index is null)
                    return null;

                animToImport = tmpModel.Animations[index.Value];
            }
            else
            {
                animToImport = tmpModel.Animations[0];
            }


            // Integrity check, for cases when something totally went wrong with assimp
            if (animToImport is null)
            {
                notifications.Notify("Animation importer encountered serious error. No animation imported.", PopupType.Error);
                return null;
            }

            // Integrity check, is there any valid frames?
            if (animToImport.Frames.Count <= 0)
            {
                notifications.Notify("Selected animation has no frames!", PopupType.Error);
                return null;
            }

            // Integrity check, number of bones = number of nodes?
            if (animToImport.NumNodes != nodeCount)
            {
                notifications.Notify("Selected animation has different number of bones!", PopupType.Error);
                return null;
            }

            return AnimationFile.FromModel(animToImport);
        }

        public static void EditSkeleton(WadToolClass tool, Configuration configuration, IWindowOwner owner)
        {
            if (tool.MainSelection?.WadArea == WadArea.Source)
                return;

            Wad2 wad = tool.GetWad(tool.MainSelection.Value.WadArea);
            var moveableId = (WadMoveableId)tool.MainSelection.Value.Id;
            var skeletonViewModel = new SkeletonEditorWindowViewModel(tool, configuration, wad, moveableId);
            DialogHost.Show(skeletonViewModel, owner);

            if (skeletonViewModel.DialogResult != true)
                return;

            tool.WadChanged(WadArea.Destination);
        }

        public static void ExportMesh(WadMesh mesh, WadToolClass tool, Configuration configuration, INotificationService notifications, IWindowOwner owner)
        {
            var saveFileDialog = new SaveFileDialog();
            saveFileDialog.Title = "Export mesh";
            saveFileDialog.InitialDirectory = PathC.GetDirectoryNameTry(tool.DestinationWad.FileName);
            saveFileDialog.Filter = BaseGeometryExporter.FileExtensions.GetFilter(true);
            saveFileDialog.AddExtension = true;
            saveFileDialog.DefaultExt = "obj";
            saveFileDialog.FileName = mesh.Name;

            if (saveFileDialog.ShowDialog(owner) != true)
                return;

            if (!saveFileDialog.FileName.IsANSI())
            {
                UserDialogs.NonANSIFilePathError(owner);
                ExportMesh(mesh, tool, configuration, notifications, owner);
                return;
            }

            try
            {
                var viewModel = new GeometryIOSettingsWindowViewModel(
                    IOSettingsPresets.GeometryExportSettingsPresets,
                    new() { Export = true }
                );

                viewModel.SelectPreset(configuration.GeometryIO_LastUsedGeometryExportPresetName);

                DialogHost.Show(viewModel, owner);

                if (viewModel.DialogResult != true)
                    return;

                configuration.GeometryIO_LastUsedGeometryExportPresetName = viewModel.SelectedPreset?.Name;

                _ = ExportMeshInBackground(mesh, notifications, saveFileDialog.FileName, viewModel.GetCurrentSettings());
            }
            catch (Exception ex)
            {
                ReportMeshExportError(notifications, ex);
            }
        }

        /// <summary>
        /// Writes a mesh to a 3D file on the thread pool, so that a large mesh does not hold up the window, and reports a broken mesh or a
        /// failed export to the user through the synchronization context of the calling thread, which the messages of the tool need.
        /// </summary>
        /// <param name="mesh">The mesh.</param>
        /// <param name="notifications">The notifications of the window that started the export, which show the messages.</param>
        /// <param name="fileName">The file, whose extension chooses the exporter.</param>
        /// <param name="settings">The export settings.</param>
        /// <returns>The export, which completes after the report is posted and never fails.</returns>
        /// <exception cref="InvalidOperationException">The calling thread has no synchronization context.</exception>
        internal static Task ExportMeshInBackground(WadMesh mesh, INotificationService notifications, string fileName, IOGeometrySettings settings)
        {
            SynchronizationContext context = SynchronizationContext.Current
                ?? throw new InvalidOperationException("A mesh export must start on a thread with a synchronization context, such as the UI thread.");

            return Task.Run(() =>
            {
                try
                {
                    if (!WadMeshFiles.Write(mesh, fileName, settings))
                        context.Post(_ => notifications.Notify("Selected mesh is broken and can't be exported.\nPlease replace this mesh with another.", PopupType.None), null);
                }
                catch (Exception ex)
                {
                    context.Post(_ => ReportMeshExportError(notifications, ex), null);
                }
            });
        }

        private static void ReportMeshExportError(INotificationService notifications, Exception exception)
        {
            logger.Error(exception, "Exporting a mesh to a 3D file failed.");
            notifications.Notify("There was an error exporting 3D model.\nException: " + exception.Message, PopupType.Error);
        }

        public static WadMesh ImportMesh(WadToolClass tool, Configuration configuration, INotificationService notifications, IWindowOwner owner)
        {
            if (tool.DestinationWad is null)
            {
                notifications.Notify("You must have a wad opened", PopupType.Error);
                return null;
            }

            var dialog = new OpenFileDialog();
            dialog.Title = "Select a 3D file that you want to see imported";
            dialog.InitialDirectory = PathC.GetDirectoryNameTry(tool.DestinationWad.FileName);
            dialog.Filter = BaseGeometryImporter.FileExtensions.GetFilter();

            if (dialog.ShowDialog(owner) != true)
                return null;

            if (!dialog.FileName.IsANSI())
            {
                UserDialogs.NonANSIFilePathError(owner);
                return ImportMesh(tool, configuration, notifications, owner);
            }

            try
            {
                var viewModel = new GeometryIOSettingsWindowViewModel(IOSettingsPresets.GeometryImportSettingsPresets, new() { ImportWadMesh = true });
                viewModel.SelectPreset(configuration.GeometryIO_LastUsedGeometryImportPresetName);

                DialogHost.Show(viewModel, owner);

                if (viewModel.DialogResult != true)
                    return null;

                configuration.GeometryIO_LastUsedGeometryImportPresetName = viewModel.SelectedPreset?.Name;

                var settings = viewModel.GetCurrentSettings();

                // A flag which allows to import untextured meshes.
                settings.ProcessUntexturedGeometry = true;

                WadMesh mesh = WadMesh.ImportFromExternalModel(dialog.FileName, settings, tool.DestinationWad.MeshTexInfosUnique.FirstOrDefault());
                if (mesh is null)
                {
                    notifications.Notify("Error loading 3D model. Check that the file format \n" +
                                        "is supported, meshes are textured and texture file is present.", PopupType.Error);
                    return null;
                }

                return mesh;
            }
            catch (Exception ex)
            {
                notifications.Notify("There was an error importing 3D model.\nException: " + ex.Message, PopupType.Error);
                return null;
            }
        }
    }
}
