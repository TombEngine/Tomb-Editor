#nullable enable

using DataFormats = System.Windows.DataFormats;
using DragEventArgs = TombLib.Input.PointerDragEventArgs;
using Nickelony.Toolkit.MessageBox;
using NLog;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Commands;
using TombEditor.Commands.LevelBuild;
using TombEditor.Commands.LevelFiles;
using TombEditor.Commands.Objects;
using TombEditor.Features.Dialogs.ImportPrj;
using TombEditor.LevelResources;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombEditor.SectorEditing;
using TombEditor.Texturing;
using TombLib;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.Engines;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Threading;
using TombLib.WPF.ViewModels;

#nullable restore

namespace TombEditor
{
    public static class EditorActions
    {
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();

        private static Editor _editor => Editor.Instance;

        public static bool ContinueOnFileDrop(IWindowOwner owner, string description)
        {
            if (!_editor.HasUnsavedChanges || _editor.Level.Settings.HasUnknownData)
                return true;

            switch (UserDialogs.Show(owner,
                "Your unsaved changes will be lost. Do you want to save?",
                description,
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2))
            {
                case MessageBoxOutcome.No:
                    return true;
                case MessageBoxOutcome.Yes:
                    return SaveLevel(owner, false);
                default:
                    return false;
            }
        }

        public static bool BuildLevel(bool autoCloseWhenDone, IWindowOwner owner)
        {
            Level level = _editor.Level;

            if (LevelBuildServices.GetBuildRefusal(level, out string fileName) is { } refusal)
            {
                _editor.SendMessage(refusal, PopupType.Error);
                return false;
            }

            string[] whatLoaded = [];

            if (CommandRefusedException.ReportOn(_editor, () => whatLoaded = LevelBuildServices.Prepare(_editor)))
                return false;

            if (whatLoaded.Length > 0)
                _editor.SendMessage(string.Join("\n", whatLoaded), PopupType.Info);

            {
                var operationVm = new TombEditor.Features.Dialogs.Operation.OperationDialogWindowViewModel("Build level", autoCloseWhenDone, false,
                    (progressReporter, cancelToken) =>
                    {
                        var statistics = CompileLevel(level, fileName, progressReporter, cancelToken);

                        // Raise an event for statistics update
                        LevelBuildServices.RaiseCompleted(_editor, statistics);

                        // Force garbage collector to compact memory
                        GC.Collect();
                    });

                DialogHost.Show(operationVm, owner);
                return operationVm.DialogResult == true;
            }
        }

        /// <summary>
        /// Fills in what a level needs to be compiled and does not have: the default sound catalog, the sounds, the stock samples and the executable path of the Tomb Engine.
        /// The settings are those of the level of the editor, or a copy of them that the caller applies afterwards; the sounds are picked from the rooms of the level of the editor.
        /// </summary>
        /// <param name="settings">The settings to fill in.</param>
        /// <returns>A description of what was added, or an empty string when nothing was.</returns>
        public static string PrepareSettingsForBuild(LevelSettings settings)
        {
            var whatLoaded = string.Empty;

            if (settings.SoundCatalogs.Count == 0)
            {
                if (settings.LoadDefaultSoundCatalog())
                    whatLoaded += "Default sound catalog was preloaded automatically.";
            }

            if (settings.SelectedSounds.Count == 0 && settings.AutoAssignSoundsIfNoSelection)
            {
                AutodetectAndAssignSounds(settings);
                whatLoaded += (string.IsNullOrEmpty(whatLoaded) ? "Sounds" : "\nAlso sounds") + " were auto-assigned because none were selected.";
            }

            if (AutoLoadSamplePath(settings))
                whatLoaded += (string.IsNullOrEmpty(whatLoaded) ? "Stock samples" : "\nAlso stock samples") + " were assigned because some samples were missing.";

            if (settings.ConvertLegacyTombEngineExecutablePath())
                whatLoaded += (string.IsNullOrEmpty(whatLoaded) ? "Executable path" : "\nAlso executable path") + " was upgraded to new TEN directory structure.";

            return whatLoaded;
        }

        /// <summary>
        /// Compiles a level with the compiler of its game version and reports the time it took.
        /// </summary>
        public static CompilerStatistics CompileLevel(Level level, string fileName, IProgressReporter progressReporter, CancellationToken cancelToken)
        {
            LevelCompiler compiler = level.Settings.GameVersion != TRVersion.Game.TombEngine
                ? new LevelCompilerClassicTR(level, fileName, progressReporter)
                : new LevelCompilerTombEngine(level, fileName, progressReporter);

            var watch = Stopwatch.StartNew();
            var statistics = compiler.CompileLevel(cancelToken);
            watch.Stop();

            progressReporter.ReportProgress(100, $"\nElapsed time: {FormatElapsedSmart(watch.Elapsed.TotalMilliseconds)}");

            return statistics;
        }

        private static string FormatElapsedSmart(double elapsedMs) =>
            FormatElapsedSmart(TimeSpan.FromMilliseconds(elapsedMs));

        private static string FormatElapsedSmart(TimeSpan t)
        {
            long totalMs = (long)Math.Round(t.TotalMilliseconds);

            if (totalMs < 1_000)
                return $"{totalMs} ms";

            if (totalMs < 60_000)
            {
                long s = totalMs / 1_000;
                long ms = totalMs % 1_000;
                return $"{s} s {ms} ms";
            }

            if (totalMs < 3_600_000)
            {
                long m = totalMs / 60_000;
                long s = (totalMs % 60_000) / 1_000;
                return $"{m} min {s} s";
            }

            // >= 1 hour
            long h = totalMs / 3_600_000;
            long m2 = (totalMs % 3_600_000) / 60_000;
            long s2 = (totalMs % 60_000) / 1_000;
            return $"{h} h {m2} min {s2} s";
        }

        public static void BuildLevelAndPlay(IWindowOwner owner, bool fastMode = false)
        {
            if (IsLaraInLevel())
            {
                // Temporarily enable fast mode if specified
                _editor.Level.Settings.FastMode = fastMode;

                if (BuildLevel(true, owner))
                    TombLauncher.Launch(_editor.Level.Settings, owner);

                // Set fast mode back off
                _editor.Level.Settings.FastMode = false;
            }
            else
                _editor.SendMessage("No Lara found. Place Lara to play level.", PopupType.Error);
        }

        public static bool IsLaraInLevel()
            => _editor?.Level is Level level && LaraStart.IsPlayable(level);

        public static bool DragDropFileSupported(DragEventArgs e, bool allow3DImport = false)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
                return false;

            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            foreach (string file in files)
                if (Wad2.FileExtensions.Matches(file) ||
                    ImageC.FileExtensions.Matches(file) ||
                    allow3DImport && BaseGeometryImporter.FileExtensions.Matches(file) ||
                    file.EndsWith(".prj", StringComparison.InvariantCultureIgnoreCase) ||
                    file.EndsWith(".prj2", StringComparison.InvariantCultureIgnoreCase))
                    return true;
            return false;
        }

        public static int DragDropCommonFiles(DragEventArgs e, IWindowOwner owner)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
                return -1;
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);

            // Is there a prj file to open?
            string prjFile = files.FirstOrDefault(file => file.EndsWith(".prj", StringComparison.InvariantCultureIgnoreCase));
            if (!string.IsNullOrEmpty(prjFile))
            {
                OpenLevelPrj(owner, prjFile);
                return files.Length - 1;
            }

            // Is there a prj2 file to open?
            string prj2File = files.FirstOrDefault(file => file.EndsWith(".prj2", StringComparison.InvariantCultureIgnoreCase));
            if (!string.IsNullOrEmpty(prj2File))
            {
                OpenLevel(owner, prj2File);
                return files.Length - 1;
            }

            // Are there any more specific files to open?
            // (Process the ones of the same type concurrently)
            IEnumerable<string> wadFiles = files.Where(file => Wad2.FileExtensions.Matches(file));
            IEnumerable<string> textureFiles = files.Where(file => ImageC.FileExtensions.Matches(file));
            new LevelWadFiles(_editor).Add(owner, wadFiles.Select(file => _editor.Level.Settings.MakeRelative(file, VariableType.LevelDirectory)));
            new LevelTextureFiles(_editor).Add(owner, textureFiles.Select(file => _editor.Level.Settings.MakeRelative(file, VariableType.LevelDirectory)));
            return files.Length - (wadFiles.Count() + textureFiles.Count()); // Unsupported file count
        }

        public static bool SaveLevel(IWindowOwner owner, bool askForPath)
        {
            var levelFiles = LevelFileServices.For(_editor);

            // Disable saving if level has unknown data (i.e. new prj2 version opened in old editor version)
            if (CommandRefusedException.ReportOn(_editor, levelFiles.RequireSavable))
                return false;

            string fileName = _editor.Level.Settings.LevelFilePath;

            // Show save dialog if necessary
            if (askForPath || string.IsNullOrEmpty(fileName))
                fileName = LevelFileDialog.BrowseFile(owner, null, fileName, "Save level", LevelSettings.FileFormatsLevel, null, true);
            if (string.IsNullOrEmpty(fileName))
                return false;

            // Save level and update state
            try
            {
                levelFiles.WriteTo(fileName);
            }
            catch (Exception exc)
            {
                logger.Error(exc, "Unable to save to \"" + fileName + "\".");
                _editor.SendMessage("There was an error while saving project file.\nException: " + exc.Message, PopupType.Error);
                return false;
            }

            return true;
        }

        public static bool ConvertLevelToTombEngine(IWindowOwner owner)
        {
            var fileName = LevelFileDialog.BrowseFile(owner, "Select project to convert",
                LevelSettings.FileFormatsLevelPrj.Concat(LevelSettings.FileFormatsLevel),
                false);

            if (string.IsNullOrEmpty(fileName))
                return false;

            var newLevel = string.Empty;

            {
                var operationVm = new TombEditor.Features.Dialogs.Operation.OperationDialogWindowViewModel("TombEngine level converter", false, true, (progressReporter, cancelToken) =>
                    newLevel = TombEngineConverter.Start(fileName, progressReporter, cancelToken));
                DialogHost.Show(operationVm, owner);

                if (operationVm.DialogResult != true || string.IsNullOrEmpty(newLevel))
                    return false;
                else
                {
                    OpenLevel(owner, newLevel);
                    return true;
                }
            }
        }

        public static bool OpenLevel(IWindowOwner owner, string fileName = null)
        {
            if (!ContinueOnFileDrop(owner, "Open level"))
                return false;

            if (string.IsNullOrEmpty(fileName))
                fileName = LevelFileDialog.BrowseFile(owner, null, fileName, "Open Tomb Editor level", LevelSettings.FileFormatsLevel, null, false);
            if (string.IsNullOrEmpty(fileName))
                return false;

            Level newLevel = null;
            try
            {
                {
                    var operationVm = new TombEditor.Features.Dialogs.Operation.OperationDialogWindowViewModel("Open level", true, true, (progressReporter, cancelToken) =>
                        newLevel = Prj2Loader.LoadFromPrj2(fileName, progressReporter, cancelToken, new Prj2Loader.Settings()));
                    DialogHost.Show(operationVm, owner);

                    if (operationVm.DialogResult != true || newLevel == null)
                        return false;

                    // Check if the level has legacy sound system and should be loaded in early versions of TE
                    if (LevelFileServices.GetIncompatibility(newLevel) is string incompatibility)
                    {
                        UserDialogs.Show(owner, incompatibility, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        newLevel = null;
                        return false;
                    }

                    LevelFileInteractiveCommands.InstallOpened(owner, _editor, newLevel, fileName);
                    newLevel = null;

                    return true;
                }
            }
            catch (Exception exc)
            {
                logger.Error(exc, "Unable to open \"" + fileName + "\"");

                if (exc is FileNotFoundException)
                {
                    new RecentLevelFiles(_editor.Settings).Remove(fileName);
                    _editor.SendMessage("Project file not found!", PopupType.Warning);
                    _editor.LevelFileNameChange();  // Updates recent files on the main form
                }
                else
                    _editor.SendMessage("There was an error while opening project file. File may be in use or may be corrupted. \nException: " + exc.Message, PopupType.Error);
                return false;
            }
        }

        public static void OpenLevelPrj(IWindowOwner owner, string fileName = null)
        {
            if (!ContinueOnFileDrop(owner, "Open level"))
                return;

            if (string.IsNullOrEmpty(fileName))
            {
                fileName = LevelFileDialog.BrowseFile(owner, "Select PRJ to import",
                                                      LevelSettings.FileFormatsLevelPrj,
                                                      false);
                if (string.IsNullOrEmpty(fileName))
                    return;
            }

            var importViewModel = new ImportPrjWindowViewModel(
                fileName,
                _editor.Settings.Get(Settings.GeneralSettings.RespectFlybyPatchOnPrjImport),
                _editor.Settings.Get(Settings.GeneralSettings.UseHalfPixelCorrectionOnPrjImport));

            DialogHost.Show(importViewModel, owner);

            if (importViewModel.DialogResult != true)
                return;

            {
                Level newLevel = null;
                {
                    var operationVm = new TombEditor.Features.Dialogs.Operation.OperationDialogWindowViewModel("Import PRJ", false, false, (progressReporter, cancelToken) =>
                        newLevel = PrjLoader.LoadFromPrj(importViewModel.PrjPath, importViewModel.SoundsPath,
                            importViewModel.RespectMousepatchOnFlybyHandling,
                            importViewModel.UseHalfPixelCorrection,
                            progressReporter, cancelToken));
                    DialogHost.Show(operationVm, owner);

                    if (operationVm.DialogResult != true || newLevel == null)
                        return;

                    foreach (Room r in newLevel.ExistingRooms)
                        r.RebuildLighting(_editor.Settings.Get(Settings.ViewportSettings.HighQualityLightPreview));

                    _editor.Level = newLevel;
                    newLevel = null;
                    GC.Collect(); // Clean up memory
                }
            }
        }

        public static bool AutoLoadSamplePath(LevelSettings settings)
        {
            if (settings.Engine.Files.SampleFolder is not { } folder)
                return false;

            var samplePath = AppContext.BaseDirectory + "\\Assets\\Samples\\" + folder;

            if (!settings.AllSoundSamplesAvailable && Directory.Exists(samplePath))
                settings.WadSoundPaths.Add(new WadSoundPath(settings.MakeRelative(samplePath, VariableType.EditorDirectory)));
            else
                return false;


            if (!settings.AllSoundSamplesAvailable)
            {
                settings.WadSoundPaths.RemoveAt(settings.WadSoundPaths.Count - 1);
                return false;
            }
            else
                return true;
        }

        public static void AutodetectAndAssignSounds(LevelSettings settings, IWindowOwner owner = null) // No owner - no confirmation
        {
            if (owner != null && settings.SelectedSounds.Count > 0 &&
                UserDialogs.Show(owner, "Deselect all sounds before autodetection?", "Deselect sounds", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
                settings.SelectedSounds.Clear();

            AssignHardcodedSounds(settings);
            AssignWadSounds(settings);
            AssignTriggerSounds(settings);
            AssignSoundSourcesSounds(settings);
        }

        public static void AssignHardcodedSounds(LevelSettings settings)
        {
            var referenceSounds = TrCatalog.GetAllFixedByDefaultSounds(settings.GameVersion);
            foreach (int id in referenceSounds.Keys.ToList())
                if (!settings.SelectedSounds.Contains(id))
                    settings.SelectedSounds.Add(id);

            foreach (var catalog in settings.SoundCatalogs)
                if (catalog.Sounds != null)
                    foreach (var sound in catalog.Sounds.SoundInfos)
                        if (sound.Global)
                            if (!settings.SelectedSounds.Contains(sound.Id))
                                settings.SelectedSounds.Add(sound.Id);

        }

        public static void AssignCatalogSounds(LevelSettings settings, ReferencedSoundCatalog catalog)
        {
            if (catalog.Sounds != null)
                foreach (var soundInfo in catalog.Sounds.SoundInfos)
                    if (!settings.SelectedSounds.Contains(soundInfo.Id))
                        settings.SelectedSounds.Add(soundInfo.Id);
        }

        public static void AssignSoundSourcesSounds(LevelSettings settings)
        {
            foreach (var room in _editor.Level.Rooms)
                if (room != null)
                    foreach (var instance in room.Objects)
                        if (instance is SoundSourceInstance)
                        {
                            var soundSource = instance as SoundSourceInstance;
                            if (soundSource.IsEmpty)
                                continue;

                            if (!settings.SelectedSounds.Contains(soundSource.SoundId))
                                settings.SelectedSounds.Add(soundSource.SoundId);
                        }
        }

        public static void AssignWadSounds(LevelSettings settings)
        {
            foreach (var wad in settings.Wads.Where(w => w.Wad != null))
                foreach (var item in wad.Wad.Moveables)
                    foreach (var anim in item.Value.Animations)
                        foreach (var cmd in anim.AnimCommands)
                            if (cmd.Type == WadAnimCommandType.PlaySound)
                                if (!settings.SelectedSounds.Contains(cmd.Parameter2))
                                    settings.SelectedSounds.Add(cmd.Parameter2);
        }

        public static void AssignTriggerSounds(LevelSettings settings)
        {
            bool hasFloodSound = settings.Engine.Triggers.HasFloodSound;

            foreach (var room in _editor.Level.Rooms)
                if (room != null)
                    foreach (var trigger in room?.Triggers)
                        if (trigger.TargetType == TriggerTargetType.FlipEffect &&
                            trigger.Target is TriggerParameterUshort)
                        {
                            int foundId = -1;
                            var feNum = ((TriggerParameterUshort)trigger.Target).Key;

                            switch (feNum)
                            {
                                case 2: // FLOOD_FX, broken in TR5 onwards
                                    if (hasFloodSound) foundId = 238;
                                    break;

                                case 3: // LARA_BUBBLES
                                    foundId = 37;
                                    break;

                                case 11: // EXPLOSION_FX
                                    foundId = 105;
                                    break;

                                case 10:  // TIMERFIELD_FX
                                case 70:  // NG (legacy 0-255)
                                case 168: // NG extended soundmap
                                    foundId = ((TriggerParameterUshort)trigger.Timer).Key;
                                    break;

                                case 71: // NG (legacy 256-370)
                                    foundId = ((TriggerParameterUshort)trigger.Timer).Key + 256;
                                    break;
                            }

                            if (foundId != -1 && !settings.SelectedSounds.Contains(foundId))
                                settings.SelectedSounds.Add(foundId);
                        }
        }
    }
}
