using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.IO
{
    public static class TombEngineConverter
    {
        public static readonly string ReferenceWadPath = Path.Combine(DefaultPaths.ProgramDirectory, "Assets", "Wads", "TombEngine.wad2");

        public static string Start(string fileName, IProgressReporter progressReporter, CancellationToken cancelToken)
        {
            if (!File.Exists(fileName))
            {
                progressReporter.ReportWarn("The specified project doesn't exist.");
                return string.Empty;
            }

            progressReporter.ReportInfo("TombEngine Project Converter");
            progressReporter.ReportInfo(" ");

            string newProject = ConvertProject(fileName, progressReporter, cancelToken);

            if (string.IsNullOrEmpty(newProject))
            {
                throw new Exception("There was an error while converting your project.");
            }

            progressReporter.ReportInfo(" ");
            progressReporter.ReportInfo("Project was converted successfully!");
            progressReporter.ReportInfo("Notes about the conversion:");
            progressReporter.ReportInfo(" ");
            progressReporter.ReportInfo("   - Enemies now have MESHSWAP slots (e.g., BADDY2 -> MESHSWAP_BADDY2), use WadTool for remapping these slots.");
            progressReporter.ReportInfo("   - Some slots are not supported and were added as ANIMATING above 16.");
            progressReporter.ReportInfo("   - TEN uses different slots for every sprite (fire, smoke). They were added from a reference Wad2.");
            progressReporter.ReportInfo("   - Soundmap has been updated to the TombEngine map. Sounds are converted from their legacy counterparts automatically");
            progressReporter.ReportInfo("   - TRNG triggers are not supported and won't be compiled.");
            progressReporter.ReportInfo("   - TEN requires new LARA object which was copied from reference Wad2.");
            progressReporter.ReportInfo("   - Weapon anims and holsters objects have changed and were also converted.");


            return newProject;
        }

        private static string ConvertProject(string source, IProgressReporter progressReporter, CancellationToken cancelToken)
        {
            try
            {
                // Load new TombEngine reference Wad2
                Wad2 referenceWad = Wad2Loader.LoadFromFile(ReferenceWadPath, true);

                // Load level and all related resources
                Level level = Path.GetExtension(source).ToLower() == ".prj" ?
                    PrjLoader.LoadFromPrj(source, string.Empty, true, false, null, cancelToken) : Prj2Loader.LoadFromPrj2(source, null, cancelToken, new Prj2Loader.Settings());

                if (level == null)
                {
                    progressReporter.ReportWarn("Error while loading level.");
                    return string.Empty;
                }

                if (level.Settings.GameVersion.Native() is not TRVersion.Game.TR4)
                {
                    if (level.Settings.GameVersion == TRVersion.Game.TombEngine)
                        progressReporter.ReportWarn("You are trying to convert a project which is already TEN project.");
                    else
                        progressReporter.ReportWarn("Only TR4, TRNG and TRNG Community Edition projects can be converted to TEN at this time.");

                    return string.Empty;
                }

                // The new files hold only what was read, so they open without a warning of their own.
                if (level.HasDamagedData)
                    progressReporter.ReportWarn("Parts of this project are damaged and could not be read. They will be missing from the converted project.");

                if (level.RepairMessage is not null)
                    progressReporter.ReportWarn(level.RepairMessage);

                // Now convert resources to new format
                List<ReferencedWad> newWads = new List<ReferencedWad>();
                Dictionary<uint, uint> remappedSlots = new Dictionary<uint, uint>();
                Dictionary<uint, uint> remappedExtraSprites = new Dictionary<uint, uint>();

                string newFileName;
                string newPath;
                bool addedTimex = false;

                // Get base remap object which is ANIMATING33 (first animating which doesn't exist in any legacy engines).
                // All wads of the level count on from it, so that two objects never get the same slot.
                bool isMoveable;
                uint remappedObjectIndex = TrCatalog.GetItemIndex(TRVersion.Game.TombEngine, "ANIMATING33", out isMoveable).Value;

                foreach (ReferencedWad wadRef in level.Settings.Wads)
                {
                    cancelToken.ThrowIfCancellationRequested();
                    Wad2 wad = wadRef.Wad;
                    Wad2 newWad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };

                    if (wad.HasDamagedData)
                        progressReporter.ReportWarn("Parts of the wad '" + wad.FileName + "' are damaged and could not be read. They will be missing from the converted wad.");

                    // Copy all objects to new wad
                    foreach (KeyValuePair<WadMoveableId, WadMoveable> moveable in wad.Moveables)
                    {
                        uint newSlot;
                        string oldId = TrCatalog.GetMoveableName(TRVersion.Game.TR4, moveable.Key.TypeId);
                        var tombEngineSlots = TrCatalog.GetMoveableTombEngineSlots(TRVersion.Game.TR4, moveable.Key.TypeId);

                        if (tombEngineSlots.Count == 0)
                        {
                            // An object that several wads have keeps the slot that it got first, so that the first wad still goes before the others.
                            if (!remappedSlots.TryGetValue(moveable.Key.TypeId, out newSlot))
                                newSlot = remappedObjectIndex++;

                            string newIdName = TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, newSlot);
                            progressReporter.ReportWarn("    Slot " + oldId + " is not supported by TombEngine and it will be remapped to " + newIdName);
                        }
                        else
                        {
                            newSlot = tombEngineSlots.First();
                        }

                        string newSlotName = TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, newSlot);

                        progressReporter.ReportInfo(oldId + " -> [" + newSlot + "] " + newSlotName);

                        if (newSlotName == "BINOCULAR_GRAPHICS" || newSlotName == "TARGET_GRAPHICS")
                        {
                            progressReporter.ReportInfo("    Skipping unneeded " + newSlotName + " slot");
                            continue;
                        }

                        moveable.Value.ConvertMoveable(level.Settings.GameVersion, referenceWad, progressReporter);

                        if (!addedTimex &&
                            (newSlotName == "MEMCARD_LOAD_INV_ITEM" || newSlotName == "MEMCARD_SAVE_INV_ITEM" ||
                             newSlotName == "PC_LOAD_INV_ITEM" || newSlotName == "PC_SAVE_INV_ITEM"))
                        {
                            progressReporter.ReportInfo("    Adding STOPWATCH from reference Wad2");

                            uint timexIndex = TrCatalog.GetItemIndex(TRVersion.Game.TombEngine, "STOPWATCH_ITEM", out isMoveable).Value;
                            newWad.Add(new WadMoveableId(timexIndex), referenceWad.Moveables[new WadMoveableId(timexIndex)]);
                            addedTimex = true;
                        }

                        if (newSlotName == "MOTORBIKE")
                        {
                            progressReporter.ReportInfo("    Adding motorbike animations for motorbike");

                            uint animsIndex = TrCatalog.GetItemIndex(TRVersion.Game.TombEngine, "MOTORBIKE_LARA_ANIMS", out isMoveable).Value;
                            newWad.Add(new WadMoveableId(animsIndex), referenceWad.Moveables[new WadMoveableId(animsIndex)]);
                        }

                        if (newSlotName == "JEEP")
                        {
                            progressReporter.ReportInfo("    Adding jeep animations for jeep");

                            uint animsIndex = TrCatalog.GetItemIndex(TRVersion.Game.TombEngine, "JEEP_LARA_ANIMS", out isMoveable).Value;
                            newWad.Add(new WadMoveableId(animsIndex), referenceWad.Moveables[new WadMoveableId(animsIndex)]);
                        }

                        if (newSlotName == "LARA")
                        {
                            newWad.Add(new WadMoveableId(0), referenceWad.Moveables[new WadMoveableId(0)]);
                        }
                        else
                        {
                            newWad.Add(new WadMoveableId(newSlot), moveable.Value);
                            if (!addedTimex && newSlotName == "STOPWATCH_ITEM")
                            {
                                addedTimex = true;
                            }
                        }

                        if (!remappedSlots.ContainsKey(moveable.Key.TypeId))
                        {
                            remappedSlots.Add(moveable.Key.TypeId, newSlot);
                        }
                    }

                    // Copy all statics
                    foreach (KeyValuePair<WadStaticId, WadStatic> staticModel in wad.Statics)
                    {
                        newWad.Statics.Add(staticModel.Key, staticModel.Value);
                    }

                    // Copy all sprite sequences
                    foreach (KeyValuePair<WadSpriteSequenceId, WadSpriteSequence> sequence in wad.SpriteSequences)
                    {
                        cancelToken.ThrowIfCancellationRequested();
                        uint newSlot;
                        string oldId = TrCatalog.GetMoveableName(TRVersion.Game.TR4, sequence.Key.TypeId);
                        uint? newId = TrCatalog.GetSpriteSequenceTombEngineSlot(TRVersion.Game.TR4, sequence.Key.TypeId);

                        if (!newId.HasValue)
                        {
                            if (!remappedExtraSprites.TryGetValue(sequence.Key.TypeId, out newSlot))
                            {
                                newSlot = remappedObjectIndex++;
                                remappedExtraSprites.Add(sequence.Key.TypeId, newSlot);
                            }
                        }
                        else
                        {
                            newSlot = newId.Value;
                        }

                        string newSlotName = TrCatalog.GetSpriteSequenceName(TRVersion.Game.TombEngine, newSlot);

                        progressReporter.ReportInfo(oldId + ": -> [" + newSlot + "] " + newSlotName);

                        if (newSlotName == "DEFAULT_SPRITES")
                        {
                            progressReporter.ReportInfo("    DEFAULT_SPRITES found, adding new sprites slots from a reference Wad2");

                            // Open TombEngine sprites Wad2
                            foreach (KeyValuePair<WadSpriteSequenceId, WadSpriteSequence> spr in referenceWad.SpriteSequences)
                            {
                                if (!newWad.Contains(spr.Key))
                                {
                                    progressReporter.ReportInfo("    Adding " + TrCatalog.GetSpriteSequenceName(TRVersion.Game.TombEngine, spr.Key.TypeId));
                                    newWad.Add(spr.Key, spr.Value);
                                }
                            }
                        }
                        else
                        {
                            newWad.Add(new WadSpriteSequenceId(newSlot), sequence.Value);
                        }
                    }

                    // Copy all sounds
                    newWad.Sounds = wad.Sounds;

                    // Set comment to indicate that wad was autoconverted
                    newWad.UserNotes = "Autoconverted from " + Path.GetFileName(source);

                    // Save the Wad2 
                    newFileName = Path.GetFileNameWithoutExtension(wad.FileName);
                    newPath = Path.Combine(
                        Path.GetDirectoryName(source),
                        Path.GetFileNameWithoutExtension(wadRef.Path) + "_TombEngine.wad2");

                    progressReporter.ReportInfo("Saving " + wadRef.Path + " to " + newPath);

                    Wad2Writer.SaveToFile(newWad, newPath);

                    newWads.Add(new ReferencedWad(
                        level.Settings,
                        level.Settings.MakeRelative(newPath, VariableType.LevelDirectory)
                        ));
                }

                level.Settings.Wads.Clear();
                level.Settings.Wads.AddRange(newWads);

                foreach (Room room in level.Rooms)
                {
                    cancelToken.ThrowIfCancellationRequested();
                    if (room != null)
                    {
                        foreach (var instance in room.Objects)
                        {
                            if (instance is MoveableInstance)
                            {
                                var mov = instance as MoveableInstance;

                                if (!remappedSlots.ContainsKey(mov.WadObjectId.TypeId))
                                {
                                    progressReporter.ReportWarn("Slot not found! " + mov.WadObjectId.TypeId);
                                }
                                else
                                {
                                    mov.WadObjectId = new WadMoveableId(remappedSlots[mov.WadObjectId.TypeId]);
                                }

                                // Untint dynamically lit moveables
                                var model = level.Settings.WadTryGetMoveable(mov.WadObjectId);
                                if (model != null && model.Meshes.Any(m => m.LightingType == WadMeshLightingType.Normals))
                                {
                                    mov.Color = Vector3.One;
                                }

                                // Convert legacy teeth spikes OCBs to real rotations
                                if (mov.WadObjectId.ToString(TRVersion.Game.TombEngine).Contains("TEETH_SPIKES"))
                                {
                                    var SPyoffs = new List<short> { -1024, 0, -512, 0, 0, 0, -512, 0 };
                                    var SPxzoffs = new List<short> { 0, 0, 512, 0, 0, 0, -512, 0 };
                                    var SPDETyoffs = new List<short> { 1024, 512, 512, 512, 0, 512, 512, 512 };
                                    var rotations = new List<float> { 180.0f, 225.0f, 270.0f, 315.0f, 0.0f, 45.0f, 90.0f, 135.0f };

                                    int angle = mov.Ocb & 7;
                                    (mov as IRotateableYXRoll).RotationY = 0.0f;

                                    if ((mov.Ocb & 8) != 0)
                                    {
                                        (mov as IRotateableYXRoll).RotationX = rotations[angle];
                                        mov.Position -= new Vector3(0.0f, 0.0f, SPxzoffs[angle]);
                                    }
                                    else
                                    {
                                        (mov as IRotateableYXRoll).Roll = -rotations[angle];
                                        mov.Position += new Vector3(SPxzoffs[angle], 0.0f, 0.0f);
                                    }

                                    mov.Position -= new Vector3(0.0f, SPyoffs[angle], 0.0f);

                                    if ((mov.Ocb & 16) != 0)
                                        mov.Ocb = 1;
                                    else if ((mov.Ocb & 32) != 0)
                                        mov.Ocb = 2;
                                    else
                                        mov.Ocb = 0;
                                }
                            }

                            if (instance is StaticInstance)
                            {
                                var st = instance as StaticInstance;

                                // Untint dynamically lit statics
                                var model = level.Settings.WadTryGetStatic(st.WadObjectId);
                                if (model != null && model.Mesh.LightingType == WadMeshLightingType.Normals)
                                {
                                    st.Color = Vector3.One;
                                }
                            }

                            if (instance is LightInstance)
                            {
                                var light = instance as LightInstance;

                                if (light.Type == LightType.FogBulb)
                                    light.Intensity /= 5.0f;
                            }

                            if (instance is IHasLuaName)
                                (instance as IHasLuaName).AllocateNewLuaName();
                        }
                    }
                }

                level.Settings.GameVersion = TRVersion.Game.TombEngine;
                level.Settings.ConvertLevelExtension();

                newPath = Path.Combine(
                    Path.GetDirectoryName(source),
                    Path.GetFileNameWithoutExtension(source) + "_TombEngine.prj2");

                Prj2Writer.SaveToPrj2(newPath, level);

                return newPath;
            }
            catch (Exception ex)
            {
                progressReporter.ReportWarn(ex.Message);
                return string.Empty;
            }
        }
    }
}
