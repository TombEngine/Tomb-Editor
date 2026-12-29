using System.Collections.Generic;

namespace TombEditor.Extensions;

/// <summary>
/// The settings of a texture file of the level, from the level settings, the texture sounds and the bump maps window. In what was read (<see cref="ILevelTextures.ReadSettingsAsync"/>), a value that the engine of the level does not have is
/// <see langword="null"/>. In a change, <see langword="null"/> leaves the value as it is.
/// </summary>
public sealed record TextureSettings
{
    /// <summary>Gets the squares of 64 by 64 pixels, row by row. A change needs only those that change.</summary>
    public IReadOnlyList<TextureTile>? Tiles { get; init; }

    /// <summary>
    /// Gets the full path of the picture with the bumps, or an empty text for none. It is as large as the texture, and the squares have no bump level of their own then. A change can also have a path with variables, like that of a
    /// <see cref="LevelPath"/>.
    /// </summary>
    public string? BumpFile { get; init; }

    /// <summary>Gets whether magenta is transparent.</summary>
    public bool? IsMagentaTransparent { get; init; }

    /// <summary>Gets whether a page that is 512 pixels wide is split into rows of 256 pixels. The textures of the faces stay at their old places when this changes.</summary>
    public bool? SplitsWidePages { get; init; }
}

/// <summary>
/// A square of 64 by 64 pixels of a texture file.
/// </summary>
/// <param name="X">The column, counted from 0.</param>
/// <param name="Y">The row, counted from 0 at the top.</param>
public sealed record TextureTile(int X, int Y)
{
    /// <summary>Gets the name of the sound of footsteps, such as <c>Stone</c>, <c>OldWood</c> or <c>Custom1</c>.</summary>
    public string? Footsteps { get; init; }

    /// <summary>Gets the strength of the bumps, from 0 to 3.</summary>
    public int? Bump { get; init; }
}

/// <summary>
/// Changes the settings of a texture file of the level.
/// </summary>
/// <param name="FileName">The full path of the file.</param>
/// <param name="Settings">What changes.</param>
/// <example>
/// Lets the first row of a file sound like metal:
/// <code>
/// await edits.ApplyAsync(new LevelEdit("Metal floor", [new ChangeTexture(file, new TextureSettings { Tiles = [.. Enumerable.Range(0, 4).Select(x => new TextureTile(x, 0) { Footsteps = "Metal" })] })]));
/// </code>
/// </example>
public sealed record ChangeTexture(string FileName, TextureSettings Settings) : LevelChange;
