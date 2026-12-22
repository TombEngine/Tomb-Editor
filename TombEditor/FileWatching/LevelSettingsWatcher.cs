using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.FileWatching
{
    public class LevelSettingsWatcher : IDisposable
    {
        private readonly FileSystemWatcherManager _watcher = new FileSystemWatcherManager();
        private readonly WeakReference<LevelSettings> _settings = new WeakReference<LevelSettings>(null);
        private readonly Action<Action> _post;
        private volatile bool _isDisposed;

        public class ChangedEventArgs<T> : EventArgs
        {
            public T Object { get; set; }
        }

        public EventHandler<ChangedEventArgs<LevelTexture>> TextureChanged { get; }
        public EventHandler<ChangedEventArgs<ReferencedWad>> WadChanged { get; }
        public EventHandler<ChangedEventArgs<ReferencedSoundCatalog>> SoundsCatalogChanged { get; }
        public EventHandler<ChangedEventArgs<ImportedGeometry>> ImportedGeometryChanged { get; }
        public EventHandler<ChangedEventArgs<ImportedGeometryTexture>> ImportedGeometryTexturesChanged { get; }

        /// <param name="post">Runs an action on the UI thread later, without waiting for it; without it an action runs at once, on the thread of the watcher.</param>
        public LevelSettingsWatcher(
            EventHandler<ChangedEventArgs<LevelTexture>> textureChanged,
            EventHandler<ChangedEventArgs<ReferencedWad>> wadChanged,
            EventHandler<ChangedEventArgs<ReferencedSoundCatalog>> soundsCatalogChanged,
            EventHandler<ChangedEventArgs<ImportedGeometry>> importedGeometryChanged,
            Action<Action> post = null)
        {
            TextureChanged = textureChanged;
            WadChanged = wadChanged;
            SoundsCatalogChanged = soundsCatalogChanged;
            ImportedGeometryChanged = importedGeometryChanged;
            ImportedGeometryTexturesChanged = (sender, e) => importedGeometryChanged(sender, new ChangedEventArgs<ImportedGeometry>());
            _post = post ?? (action => action());
        }

        public void Dispose()
        {
            _isDisposed = true;
            _watcher.Dispose();
        }

        private LevelSettings Settings
        {
            get
            {
                LevelSettings result;
                _settings.TryGetTarget(out result);
                return result;
            }
        }

        // Takes over a reload on the UI thread. The watcher thread never waits for the UI thread, because the UI thread waits for a reload to end when the list of files changes.
        // So the reload can arrive when the watching ended with its level, or when the resource left the level or got another file: then it is dropped.
        private void TakeOver(Func<LevelSettings, bool> isWanted, Action<LevelSettings> apply)
            => _post(() =>
            {
                if (!_isDisposed && Settings is { } settings && isWanted(settings))
                    apply(settings);
            });

        private static bool IsInList<T>(IEnumerable<T> list, T item) where T : class
            => list.Any(other => ReferenceEquals(other, item));

        private class WatchedTexture : FileSystemWatcherManager.WatchedObj
        {
            public LevelSettingsWatcher Parent;
            public LevelTexture Texture;
            public override IEnumerable<string> Files => new[] { Parent.Settings?.MakeAbsolute(Texture.Path) };
            public override IEnumerable<string> Directories => null;
            public override string Name => PathC.GetFileNameWithoutExtensionTry(Parent.Settings?.MakeAbsolute(Texture.Path));
            public override bool IsRepresentingSameObject(FileSystemWatcherManager.WatchedObj other) => Texture.Equals((other as WatchedTexture)?.Texture);
            public override void TryReload(FileSystemWatcherManager sender, FileSystemWatcherManager.ReloadArgs e)
            {
                LevelSettings settings = Parent.Settings;
                if (settings == null)
                    return;

                string file = settings.MakeAbsolute(Texture.Path);
                var textureTemp = (LevelTexture)(Texture.Clone());
                textureTemp.Reload(settings);

                if (textureTemp.LoadException != null && !e.IsLastAttempt)
                    throw textureTemp.LoadException;

                Parent.TakeOver(live => IsInList(live.Textures, Texture) && live.MakeAbsolute(Texture.Path) == file &&
                    Texture.Convert512PixelsToDoubleRows == textureTemp.Convert512PixelsToDoubleRows &&
                    Texture.ReplaceMagentaWithTransparency == textureTemp.ReplaceMagentaWithTransparency, live =>
                {
                    Texture.AssignContent(textureTemp);
                    Parent.TextureChanged(null, new ChangedEventArgs<LevelTexture> { Object = Texture });
                });
            }
        }

        private class WatchedWad : FileSystemWatcherManager.WatchedObj
        {
            public LevelSettingsWatcher Parent;
            public ReferencedWad Wad;
            public override IEnumerable<string> Files => GetAllAssociatedFiles();
            public override IEnumerable<string> Directories => null;
            public override string Name => PathC.GetFileNameWithoutExtensionTry(Parent.Settings?.MakeAbsolute(Wad.Path));
            public override bool IsRepresentingSameObject(FileSystemWatcherManager.WatchedObj other) => Wad.Equals((other as WatchedWad)?.Wad);
            public override void TryReload(FileSystemWatcherManager sender, FileSystemWatcherManager.ReloadArgs e)
            {
                LevelSettings settings = Parent.Settings;
                if (settings == null)
                    return;

                string file = settings.MakeAbsolute(Wad.Path);
                ReferencedWad newWad = Wad.Clone();
                newWad.Reload(settings);

                if (newWad.LoadException != null)
                    throw newWad.LoadException;

                Parent.TakeOver(live => IsInList(live.Wads, Wad) && live.MakeAbsolute(Wad.Path) == file, live =>
                {
                    Wad.AssignContent(newWad);
                    Parent.WadChanged(null, new ChangedEventArgs<ReferencedWad> { Object = Wad });
                });
            }

            private List<string> GetAllAssociatedFiles()
            {
                var result = new List<string>() { Parent.Settings?.MakeAbsolute(Wad.Path) };

                if (!string.IsNullOrEmpty(result[0]) && result[0].EndsWith(".wad", StringComparison.InvariantCultureIgnoreCase))
                {
                    var wasPath = Path.ChangeExtension(result[0], ".was");
                    var swdPath = Path.ChangeExtension(result[0], ".swd");
                    if (File.Exists(wasPath)) result.Add(wasPath);
                    if (File.Exists(swdPath)) result.Add(swdPath);
                }
                return result;
            }
        }

        private class WatchedImportedGeometry : FileSystemWatcherManager.WatchedObj
        {
            public LevelSettingsWatcher Parent;
            public ImportedGeometry ImportedGeometry;
            public override IEnumerable<string> Files => GetAllAssociatedFiles();
            public override IEnumerable<string> Directories => null;
            public override string Name => PathC.GetFileNameWithoutExtensionTry(Parent.Settings?.MakeAbsolute(ImportedGeometry.Info.Path));
            public override bool IsRepresentingSameObject(FileSystemWatcherManager.WatchedObj other) => ImportedGeometry.Equals((other as WatchedImportedGeometry)?.ImportedGeometry);
            public override void TryReload(FileSystemWatcherManager sender, FileSystemWatcherManager.ReloadArgs e)
            {
                LevelSettings settings = Parent.Settings;
                if (settings == null)
                    return;

                Parent.TakeOver(live => IsInList(live.ImportedGeometries, ImportedGeometry), live =>
                {
                    // It would be very nice if we could do this concurrently.
                    // However we can't because reloading depends on the entire level settings :(
                    live.ImportedGeometryUpdate(ImportedGeometry, ImportedGeometry.Info);
                    Parent.ImportedGeometryChanged(null, new ChangedEventArgs<ImportedGeometry> { Object = ImportedGeometry });

                    if (ImportedGeometry.LoadException != null)
                        sender.Retry(e);
                });
            }

            private List<string> GetAllAssociatedFiles()
            {
                var result = new List<string>() { Parent.Settings?.MakeAbsolute(ImportedGeometry.Info.Path) };

                if (!string.IsNullOrEmpty(result[0]) && result[0].EndsWith(".obj", StringComparison.InvariantCultureIgnoreCase))
                {
                    var mtlPath = Path.ChangeExtension(result[0], ".mtl");
                    if (File.Exists(mtlPath)) result.Add(mtlPath);
                }
                return result;
            }
        }

        private class WatchedImportedGeometryTexture : FileSystemWatcherManager.WatchedObj
        {
            public LevelSettingsWatcher Parent;
            public ImportedGeometryTexture ImportedGeometryTexture;
            public override IEnumerable<string> Files => new[] { Parent.Settings?.MakeAbsolute(ImportedGeometryTexture.AbsolutePath) };
            public override IEnumerable<string> Directories => null;
            public override string Name => PathC.GetFileNameWithoutExtensionTry(Parent.Settings?.MakeAbsolute(ImportedGeometryTexture.AbsolutePath));
            public override bool IsRepresentingSameObject(FileSystemWatcherManager.WatchedObj other) => ImportedGeometryTexture.Equals((other as WatchedImportedGeometryTexture)?.ImportedGeometryTexture);
            public override void TryReload(FileSystemWatcherManager sender, FileSystemWatcherManager.ReloadArgs e)
            {
                LevelSettings settings = Parent.Settings;
                if (settings == null)
                    return;

                ImportedGeometryTexture importedGeometryTextureReloaded = new ImportedGeometryTexture(ImportedGeometryTexture.AbsolutePath);
                Parent.TakeOver(live => IsInList(live.ImportedGeometries.SelectMany(geometry => geometry.Textures), ImportedGeometryTexture), live =>
                {
                    ImportedGeometryTexture.Assign(importedGeometryTextureReloaded);
                    Parent.ImportedGeometryTexturesChanged(null, new ChangedEventArgs<ImportedGeometryTexture> { Object = ImportedGeometryTexture });
                });
            }
        }

        public void WatchLevelSettings(LevelSettings settings)
        {
            var listOfWatchedObjs = new List<FileSystemWatcherManager.WatchedObj>();
            foreach (LevelTexture texture in settings.Textures)
                listOfWatchedObjs.Add(new WatchedTexture { Parent = this, Texture = texture });
            foreach (ReferencedWad wad in settings.Wads)
                listOfWatchedObjs.Add(new WatchedWad { Parent = this, Wad = wad });
            foreach (ReferencedSoundCatalog catalog in settings.SoundCatalogs)
                listOfWatchedObjs.Add(new WatchedSoundCatalog { Parent = this, SoundsCatalog = catalog });
            foreach (ImportedGeometry importedGeometry in settings.ImportedGeometries)
                listOfWatchedObjs.Add(new WatchedImportedGeometry { Parent = this, ImportedGeometry = importedGeometry });
            foreach (ImportedGeometryTexture importedGeometryTexture in settings.ImportedGeometries.SelectMany(geometry => geometry.Textures).Distinct())
                listOfWatchedObjs.Add(new WatchedImportedGeometryTexture { Parent = this, ImportedGeometryTexture = importedGeometryTexture });
            _watcher.UpdateAllFiles(listOfWatchedObjs, () => _settings.SetTarget(settings));
        }

        private class WatchedSoundCatalog : FileSystemWatcherManager.WatchedObj
        {
            public LevelSettingsWatcher Parent;
            public ReferencedSoundCatalog SoundsCatalog;
            public override IEnumerable<string> Files => new[] { Parent.Settings?.MakeAbsolute(SoundsCatalog.Path) };
            public override IEnumerable<string> Directories => Parent.Settings?.WadSoundPaths?.Select(path => Parent.Settings?.MakeAbsolute(path.Path));
            public override string Name => PathC.GetFileNameWithoutExtensionTry(Parent.Settings?.MakeAbsolute(SoundsCatalog.Path));
            public override bool IsRepresentingSameObject(FileSystemWatcherManager.WatchedObj other) => SoundsCatalog.Equals((other as WatchedSoundCatalog)?.SoundsCatalog);
            public override void TryReload(FileSystemWatcherManager sender, FileSystemWatcherManager.ReloadArgs e)
            {
                LevelSettings settings = Parent.Settings;
                if (settings == null)
                    return;

                string file = settings.MakeAbsolute(SoundsCatalog.Path);
                ReferencedSoundCatalog newCatalog = SoundsCatalog.Clone();
                newCatalog.Reload(settings);

                if (newCatalog.LoadException != null && !e.IsLastAttempt)
                    throw newCatalog.LoadException;

                Parent.TakeOver(live => IsInList(live.SoundCatalogs, SoundsCatalog) && live.MakeAbsolute(SoundsCatalog.Path) == file, live =>
                {
                    SoundsCatalog.AssignContent(newCatalog);
                    Parent.SoundsCatalogChanged(null, new ChangedEventArgs<ReferencedSoundCatalog> { Object = SoundsCatalog });
                });
            }
        }

        public void RestartReloading() => _watcher.RestartReloading();

        public void StopReloading() => _watcher.StopReloading();
    }
}
