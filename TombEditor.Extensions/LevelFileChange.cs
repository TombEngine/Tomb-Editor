namespace TombEditor.Extensions;

/// <summary>
/// Adds a file to those that the level uses, with what the level settings window does then. The editor reads it in the background, before the edit begins, and refuses the edit when it cannot be read.
/// </summary>
/// <remarks>
/// The sound catalog beside a wad comes along with all its sounds, unless the level has it already. When all wads are for one engine, the level gets this engine as with <see cref="LevelSetup.Engine"/>.
/// The changes of files, textures and settings of an edit are made in their order. All its other changes are checked with the level before them, so paint with a new texture in the next edit; <see cref="ILevelEdits.RunGroupAsync"/>
/// makes both one undo step.
/// </remarks>
/// <param name="Kind">The kind: a texture, a wad, a sound catalog or the model of an imported geometry. The other pictures are in <see cref="LevelSetup"/>.</param>
/// <param name="Path">The full path, which the level stores relative to its own folder when it can, or a path with variables like that of a <see cref="LevelPath"/>. The level does not have the file yet.</param>
/// <example>
/// Adds a page of textures and puts it before the others:
/// <code>
/// await edits.ApplyAsync(new LevelEdit("Add shared textures", [new AddLevelFile(LevelFileKind.Texture, file) { Index = 0 }]));
/// </code>
/// Brings a model into the level and places it, which is one undo step:
/// <code>
/// await edits.RunGroupAsync("Place model", async () =&gt;
/// {
///     await edits.ApplyAsync(new LevelEdit("Add model", [new AddLevelFile(LevelFileKind.ImportedGeometry, file)]));
///     await edits.ApplyAsync(new LevelEdit("Place", [new AddObject(LevelObjectKind.ImportedGeometry, room, place) { GeometryFile = file }]));
/// });
/// </code>
/// </example>
public sealed record AddLevelFile(LevelFileKind Kind, string Path) : LevelChange
{
    /// <summary>Gets the place among the files of its kind, counted from 0 as in <see cref="LevelContent.Files"/>, or <see langword="null"/> for the end. When two wads have the same slot, the first one counts.</summary>
    public int? Index { get; init; }

    /// <summary>
    /// Gets the name of the settings for the scale and the axes of a model, as the import window of the editor lists the ones that come with it, such as <c>Normal scale to TR scale</c>, or
    /// <see langword="null"/> for the first of them. Only a model has any.
    /// </summary>
    public string? Preset { get; init; }

    /// <summary>Gets the factor by which a model gets larger than in its file, above 0, or <see langword="null"/> for the one of <see cref="Preset"/>. Only a model has any.</summary>
    /// <example>
    /// Adds a folder of models that were made in meters, where a sector of 1024 units is two meters:
    /// <code>
    /// await edits.ApplyAsync(new LevelEdit("Add props", [.. Directory.GetFiles(folder, "*.obj").Select(file =&gt; new AddLevelFile(LevelFileKind.ImportedGeometry, file) { Scale = 512 })]));
    /// </code>
    /// </example>
    public float? Scale { get; init; }

    /// <summary>Gets the name of a model in the level, or <see langword="null"/> for the one of its file. Only a model has any.</summary>
    public string? Name { get; init; }
}

/// <summary>
/// Gives a texture, a wad or a sound catalog of the level another file, such as one that was moved. What uses it stays: faces keep the texture, with the same corners. The editor reads the file as with <see cref="AddLevelFile"/>.
/// The commands <c>ReloadTextures</c>, <c>ReloadWads</c> and <c>ReloadSounds</c> of the editor read all files of a kind again.
/// </summary>
/// <param name="Kind">The kind.</param>
/// <param name="FileName">The full path of the file that the level has, also one that is missing (<see cref="LevelFile.Problem"/>).</param>
/// <param name="Path">The new file, as in <see cref="AddLevelFile"/>.</param>
public sealed record ReplaceLevelFile(LevelFileKind Kind, string FileName, string Path) : LevelChange;

/// <summary>
/// Moves a texture, a wad or a sound catalog to another place among the files of its kind.
/// </summary>
/// <param name="Kind">The kind.</param>
/// <param name="FileName">The full path of the file.</param>
/// <param name="Index">The place that it has afterwards, counted from 0.</param>
public sealed record MoveLevelFile(LevelFileKind Kind, string FileName, int Index) : LevelChange;

/// <summary>
/// Takes a texture, a wad, a sound catalog or a model out of the level. The file itself stays where it is. Faces and animated textures lose a texture, and imported geometries a model.
/// </summary>
/// <param name="Kind">The kind.</param>
/// <param name="FileName">The full path of the file.</param>
public sealed record RemoveLevelFile(LevelFileKind Kind, string FileName) : LevelChange;
