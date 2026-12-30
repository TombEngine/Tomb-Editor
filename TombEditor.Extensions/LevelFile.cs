using System.Numerics;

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

    /// <summary>
    /// Gets the name of the engine that a wad was made for, as in <see cref="LevelContent.Engine"/>, or <see langword="null"/> for another file or a wad that could not be loaded. A wad of another engine than that of the level can
    /// have objects that do not fit its slots.
    /// </summary>
    public string? Engine { get; init; }

    /// <summary>Gets the width of a picture with textures in pixels, or <see langword="null"/> for another file or one that could not be loaded.</summary>
    public int? Width { get; init; }

    /// <summary>Gets the height of a picture with textures in pixels, or <see langword="null"/> for another file or one that could not be loaded.</summary>
    public int? Height { get; init; }

    /// <summary>Gets the name that a model has in the level, or <see langword="null"/> for another file.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the factor by which the model is larger in the level than in its file, or <see langword="null"/> for another file.</summary>
    public float? Scale { get; init; }

    /// <summary>Gets the number of triangles of a model, or <see langword="null"/> for another file or one that could not be loaded.</summary>
    public int? TriangleCount { get; init; }

    /// <summary>Gets how long a model is along X, Y and Z in units, with its <see cref="Scale"/>, or <see langword="null"/> for another file or one that could not be loaded.</summary>
    public Vector3? Size { get; init; }
}
