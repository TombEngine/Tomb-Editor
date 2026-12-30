using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.IO;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData
{
    public class ReferencedSoundCatalog : ICloneable, IReloadableResource, IEquatable<ReferencedSoundCatalog>
    {
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();

        public class UniqueIDType { }
        public UniqueIDType UniqueID { get; private set; } = new UniqueIDType();

        public string Path { get; internal set; }
        public WadSounds Sounds { get; private set; }

        public ReferencedSoundCatalog()
        {
            Path = null;
            Reload(null);
        }

        public ReferencedSoundCatalog(LevelSettings settings, string path, IDialogHandler progressReporter = null)
        {
            Path = path;
            Reload(settings, progressReporter);
        }

        public void Reload(LevelSettings settings, IDialogHandler progressReporter = null)
        {
            if (string.IsNullOrEmpty(Path))
            {
                Sounds = null;
                LoadException = new Exception("Path is empty.");
                return;
            }

            // Load the catalog
            try
            {
                var path = settings.MakeAbsolute(Path);
                if (File.Exists(path))
                {
                    WadSounds newSounds = WadSounds.ReadFromFile(path);
                    Sounds = newSounds;
                    LoadException = null;
                }
                else
                    LoadException = new Exception("File not found: " + path);
            }
            catch (Exception exc)
            {
                logger.Warn(exc, "Unable to load catalog '" + Path + "'.");
                Sounds = null;
                LoadException = exc;
            }
        }

        public ReloadableResourceType ResourceType { get { return ReloadableResourceType.SoundCatalog; } }
        public Exception LoadException { get; set; }
        public IEnumerable<FileFormat> FileExtensions => WadSounds.FileExtensions;
        public List<IReloadableResource> GetResourceList(LevelSettings settings) => settings.SoundCatalogs.Select(i => i as IReloadableResource).ToList();

        public string GetPath() => Path;
        public void SetPath(LevelSettings settings, string path)
        {
            Path = path;
            Reload(settings);
        }

        public void Assign(ReferencedSoundCatalog other)
        {
            Path = other.Path;
            Sounds = other.Sounds;
            LoadException = other.LoadException;
        }

        /// <summary>
        /// Takes over what a copy of this object read from the file, and keeps the path.
        /// </summary>
        public void AssignContent(ReferencedSoundCatalog other)
        {
            Sounds = other.Sounds;
            LoadException = other.LoadException;
        }

        /// <summary>
        /// Takes over the file of another sound catalog, its path and what was read from it, and stays the same one for everything that uses it.
        /// </summary>
        public void AssignFile(ReferencedSoundCatalog other)
        {
            Path = other.Path;
            AssignContent(other);
        }

        public ReferencedSoundCatalog Clone() => (ReferencedSoundCatalog)MemberwiseClone(); // Don't copy the data pointer
        object ICloneable.Clone() => Clone();

        public bool Equals(ReferencedSoundCatalog other)
        {
            if (other == null) return false;
            return (UniqueID == other.UniqueID && Path?.ToLower() == other.Path?.ToLower());
        }
    }
}
