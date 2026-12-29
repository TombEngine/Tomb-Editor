namespace TombEditor.Extensions;

/// <summary>
/// The kinds of files that a level uses. A later version can add some.
/// </summary>
public enum LevelFileKind
{
    /// <summary>A picture with the textures of the rooms.</summary>
    Texture,

    /// <summary>A wad.</summary>
    Wad,

    /// <summary>A sound catalog.</summary>
    SoundCatalog,

    /// <summary>A model file of an imported geometry. The pictures that it needs are not in the list.</summary>
    ImportedGeometry,

    /// <summary>The picture of the font.</summary>
    Font,

    /// <summary>The picture of the sky.</summary>
    Sky,

    /// <summary>The picture with the extra sprites.</summary>
    ExtraSprites
}

/// <summary>
/// A file that a level uses.
/// </summary>
/// <param name="Kind">What the level uses it for.</param>
/// <param name="FileName">The full path.</param>
public sealed record LevelFile(LevelFileKind Kind, string FileName)
{
    /// <summary>Gets why the editor could not load the file, or <see langword="null"/> when it did or never loads this kind.</summary>
    public string? Problem { get; init; }

    /// <summary>Gets the width of a picture with textures in pixels, or <see langword="null"/> for another file or one that could not be loaded.</summary>
    public int? Width { get; init; }

    /// <summary>Gets the height of a picture with textures in pixels, or <see langword="null"/> for another file or one that could not be loaded.</summary>
    public int? Height { get; init; }
}
