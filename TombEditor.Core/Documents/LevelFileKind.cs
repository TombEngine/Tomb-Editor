namespace TombEditor.Documents;

/// <summary>
/// A kind of file that the settings of a level reference, as the watcher of the level files reports a reload of one.
/// </summary>
public enum LevelFileKind
{
    /// <summary>A texture of the level.</summary>
    Texture,

    /// <summary>A wad of the level, or a sound file of the wad.</summary>
    Wad,

    /// <summary>A sound catalog of the level.</summary>
    SoundCatalog,

    /// <summary>Imported geometry of the level, its material file or one of its textures.</summary>
    ImportedGeometry
}
