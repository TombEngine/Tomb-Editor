using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// Reads meshes and animations from files or makes meshes from data, and writes the models and the animations of the open wads to files. It can be used on any thread, and it works in the background: WadTool stays usable, and nothing
/// asks the user.
/// Only WadTool implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// A preset says how the axes, the scale and the textures of a file are read or written. They are those of the import and export windows, and their names are what the user sees there. The path of
/// a file can have only characters that the 3D libraries can handle, as in the windows.
/// </remarks>
/// <example>
/// Takes the shine from the mesh of a static:
/// <code>
/// WadModel? model = await wads.ReadModelAsync(WadPlace.Destination, slot);
/// ExtensionMesh dull = model!.Parts[0].Mesh with { Faces = [.. model.Parts[0].Mesh.Faces.Select(face =&gt; face with { Shine = 0 })] };
///
/// IReadOnlyList&lt;IWadMesh&gt; made = await models.CreateAsync([dull]);
///
/// await edits.ApplyAsync(new WadEdit("Take the shine", [new SetStatic(slot) { Mesh = made[0], KeepBoxes = true }]));
/// </code>
/// </example>
public interface IWadModels
{
    /// <summary>Gets the names of the presets for <see cref="ReadAsync"/>. The first one is the default.</summary>
    IReadOnlyList<string> ImportPresets { get; }

    /// <summary>Gets the names of the presets for <see cref="ExportAsync(WadPlace, WadSlot, string, ModelFileOptions?, CancellationToken)"/>. The first one is the default.</summary>
    IReadOnlyList<string> ExportPresets { get; }

    /// <summary>Gets the names of the presets for <see cref="ReadAnimationsAsync"/>.</summary>
    IReadOnlyList<string> AnimationPresets { get; }

    /// <summary>
    /// Reads what the presets do, and which ones the user took last.
    /// </summary>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>The presets, in the order of their names in the lists above.</returns>
    /// <example>
    /// How high a model will be after the import, in the units of the game:
    /// <code>
    /// ModelPresets presets = await models.ReadPresetsAsync();
    /// ModelPreset preset = presets.Import.FirstOrDefault(item =&gt; item.IsLastUsed) ?? presets.Import[0];
    /// float height = heightInFile * preset.Scale;
    /// </code>
    /// </example>
    /// <exception cref="OperationCanceledException">The read was canceled, or WadTool has ended.</exception>
    Task<ModelPresets> ReadPresetsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the meshes of a file as one mesh for the destination wad. The wad does not change: <see cref="SetStatic"/> puts the mesh into it.
    /// </summary>
    /// <param name="file">The full path of the file. Its extension names the format.</param>
    /// <param name="options">How the file is read, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Ends the wait for the mesh.</param>
    /// <returns>The mesh.</returns>
    /// <exception cref="ArgumentException">No such preset exists, or the format or the path is not one that WadTool can read.</exception>
    /// <exception cref="OperationCanceledException">The work was canceled, or WadTool has ended.</exception>
    /// <exception cref="InvalidOperationException">No destination wad is open, or the file has no mesh that could be read.</exception>
    Task<IWadMesh> ReadAsync(string file, ModelFileOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Makes meshes for the destination wad from data. The wad does not change, as with <see cref="ReadAsync"/>.
    /// </summary>
    /// <param name="meshes">The data, such as meshes of <see cref="IOpenWads.ReadModelAsync"/> with changes, or what the extension has read from files of its own. One call for all of them is faster than one for each.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The meshes, in the same order.</returns>
    /// <remarks>
    /// The rules are those of an import: directions that are missing are worked out, a face without a texture gets one of the wad, what a face shows ends at the edge of its picture, and a corner keeps its
    /// four strongest bones. A picture that the wad has already is not stored again.
    /// </remarks>
    /// <exception cref="ArgumentException">A wad cannot hold one of the meshes, for example because a face has a corner that does not exist. The message says why.</exception>
    /// <exception cref="OperationCanceledException">The work was canceled, or WadTool has ended.</exception>
    /// <exception cref="InvalidOperationException">No destination wad is open.</exception>
    Task<IReadOnlyList<IWadMesh>> CreateAsync(IReadOnlyList<ExtensionMesh> meshes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes a moveable or a static to a file, as it is when the method is called. An existing file is replaced.
    /// </summary>
    /// <param name="place">The wad.</param>
    /// <param name="slot">The slot of the object.</param>
    /// <param name="file">The full path of the file. Its extension names the format, and only some formats take the animations of a moveable.</param>
    /// <param name="options">How the file is written, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels an export that has not begun to write. One that has begun ends, so no half file is left.</param>
    /// <returns>What the file has.</returns>
    /// <exception cref="ArgumentException">The slot is empty or has nothing to write, no such preset exists, or the format or the path is not one that WadTool can write.</exception>
    /// <exception cref="OperationCanceledException">The work was canceled, or WadTool has ended.</exception>
    /// <exception cref="InvalidOperationException">No wad is open in the place, or the file could not be written.</exception>
    Task<ExportedModel> ExportAsync(WadPlace place, WadSlot slot, string file, ModelFileOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes one mesh to a file, such as a part of a moveable. An existing file is replaced, and no wad has to be open.
    /// </summary>
    /// <param name="mesh">The mesh, of <see cref="ReadAsync"/> or <see cref="CreateAsync"/>. Its pictures get its name, with an underscore for each character that a file name cannot have, so give each mesh for one folder a name of its own.</param>
    /// <param name="file">The full path of the file. Its extension names the format.</param>
    /// <param name="options">How the file is written, or <see langword="null"/> for the defaults. A mesh has no animations.</param>
    /// <param name="cancellationToken">Cancels an export that has not begun to write. One that has begun ends, so no half file is left.</param>
    /// <returns>What the file has.</returns>
    /// <example>
    /// Writes the last part of a figure, such as the head of Lara, to work on it in a 3D program:
    /// <code>
    /// WadModel? figure = await wads.ReadModelAsync(WadPlace.Destination, slot);
    /// IReadOnlyList&lt;IWadMesh&gt; made = await models.CreateAsync([figure!.Parts[^1].Mesh]);
    ///
    /// await models.ExportAsync(made[0], file);
    /// </code>
    /// </example>
    /// <exception cref="ArgumentException">The mesh is not one of WadTool, no such preset exists, or the format or the path is not one that WadTool can write.</exception>
    /// <exception cref="OperationCanceledException">The work was canceled, or WadTool has ended.</exception>
    /// <exception cref="InvalidOperationException">The mesh is broken, or the file could not be written.</exception>
    Task<ExportedModel> ExportAsync(IWadMesh mesh, string file, ModelFileOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the animations of a file: the only one of an <c>.anim</c> file of the animation editor or of a <c>.trw</c> file, or all with key frames of a 3D file. No wad changes: <see cref="SetAnimations"/>
    /// and <see cref="ImportFrames"/> put them into a moveable, which must have as many bones.
    /// </summary>
    /// <param name="file">The full path of the file. Its extension names the format.</param>
    /// <param name="options">How the file is read, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Ends the wait for the animations.</param>
    /// <returns>The animations.</returns>
    /// <example>
    /// Gives an animation the movement of a file:
    /// <code>
    /// IReadOnlyList&lt;FileAnimation&gt; read = await models.ReadAnimationsAsync(file);
    ///
    /// await edits.ApplyAsync(new WadEdit("Import a walk", [new EditAnimations(slot, [new ImportFrames(0, read[0])])]));
    /// </code>
    /// </example>
    /// <exception cref="ArgumentException">No such preset exists, or the format or the path is not one that WadTool can read.</exception>
    /// <exception cref="OperationCanceledException">The work was canceled, or WadTool has ended.</exception>
    /// <exception cref="InvalidOperationException">The file could not be read, or it has no animation with key frames.</exception>
    Task<IReadOnlyList<FileAnimation>> ReadAnimationsAsync(string file, AnimationFileOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes an animation of a moveable with everything that it has to an <c>.anim</c> file, which the animation editor reads too. An existing file is replaced. <see cref="ExportAsync(WadPlace, WadSlot, string, ModelFileOptions?, CancellationToken)"/>
    /// writes the movement to 3D files.
    /// </summary>
    /// <param name="place">The wad.</param>
    /// <param name="slot">The slot of the moveable.</param>
    /// <param name="animation">The number of the animation.</param>
    /// <param name="file">The full path of the file.</param>
    /// <param name="cancellationToken">Cancels an export that has not begun to write.</param>
    /// <returns>The export.</returns>
    /// <exception cref="ArgumentException">The slot has no such animation, or the file is no <c>.anim</c> file.</exception>
    /// <exception cref="OperationCanceledException">The work was canceled, or WadTool has ended.</exception>
    /// <exception cref="InvalidOperationException">No wad is open in the place, or the file could not be written.</exception>
    Task ExportAnimationAsync(WadPlace place, WadSlot slot, int animation, string file, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes a picture to a <c>.png</c> file, for example before <see cref="SetPictureFile"/> makes it a file of its own. An existing file is replaced.
    /// </summary>
    /// <param name="picture">The picture.</param>
    /// <param name="file">The full path of the file.</param>
    /// <param name="cancellationToken">Cancels an export that has not begun to write.</param>
    /// <returns>The export.</returns>
    /// <example>
    /// Gives a picture of the wad a file beside it:
    /// <code>
    /// await models.ExportPictureAsync(picture, file);
    /// await edits.ApplyAsync(new WadEdit("Write a picture", [new SetPictureFile(picture, file)]));
    /// </code>
    /// </example>
    /// <exception cref="ArgumentException">The file is no <c>.png</c> file.</exception>
    /// <exception cref="OperationCanceledException">The work was canceled.</exception>
    /// <exception cref="InvalidOperationException">The file could not be written.</exception>
    Task ExportPictureAsync(ExtensionPicture picture, string file, CancellationToken cancellationToken = default);
}

/// <summary>
/// The presets for 3D files that WadTool comes with. Those that the user has made in the windows are not among them.
/// </summary>
public sealed record ModelPresets
{
    /// <summary>Gets the presets for <see cref="IWadModels.ReadAsync"/>.</summary>
    public IReadOnlyList<ModelPreset> Import { get; init; } = [];

    /// <summary>Gets the presets for <see cref="IWadModels.ExportAsync(WadPlace, WadSlot, string, ModelFileOptions?, CancellationToken)"/>.</summary>
    public IReadOnlyList<ModelPreset> Export { get; init; } = [];

    /// <summary>Gets the presets for <see cref="IWadModels.ReadAnimationsAsync"/>. The turns of the bones are read as if Y and Z were swapped, unless <see cref="ModelPreset.TurnsFollowAxes"/> is set.</summary>
    public IReadOnlyList<ModelPreset> Animations { get; init; } = [];
}

/// <summary>
/// What a preset does with the positions of a 3D file. First the axes are swapped, X with Y, then X with Z, then Y with Z, and then they are mirrored.
/// </summary>
/// <param name="Name">The name, as in <see cref="ModelFileOptions.Preset"/>.</param>
public sealed record ModelPreset(string Name)
{
    /// <summary>Gets how many units of the game one unit of the file is. An import multiplies by it, and an export divides.</summary>
    public float Scale { get; init; } = 1;

    /// <summary>Gets whether X and Y are swapped.</summary>
    public bool SwapsXY { get; init; }

    /// <summary>Gets whether X and Z are swapped.</summary>
    public bool SwapsXZ { get; init; }

    /// <summary>Gets whether Y and Z are swapped.</summary>
    public bool SwapsYZ { get; init; }

    /// <summary>Gets whether X changes its sign.</summary>
    public bool MirrorsX { get; init; }

    /// <summary>Gets whether Y changes its sign.</summary>
    public bool MirrorsY { get; init; }

    /// <summary>Gets whether Z changes its sign.</summary>
    public bool MirrorsZ { get; init; }

    /// <summary>Gets whether the turns of the bones of an animation follow these axes, and the positions of its key frames the scale.</summary>
    public bool TurnsFollowAxes { get; init; }

    /// <summary>Gets whether the user took this one last in the windows of WadTool. None is when they took one of their own, or none yet.</summary>
    public bool IsLastUsed { get; init; }
}

/// <summary>
/// How a 3D file is read or written.
/// </summary>
public sealed record ModelFileOptions
{
    /// <summary>Gets the name of the preset (<see cref="IWadModels.ImportPresets"/>, <see cref="IWadModels.ExportPresets"/>), or <see langword="null"/> for the first one.</summary>
    public string? Preset { get; init; }

    /// <summary>Gets the numbers of the animations that an export of a moveable writes, or <see langword="null"/> for all. Only some formats take them.</summary>
    public IReadOnlyList<int>? Animations { get; init; }
}

/// <summary>
/// How a file with animations is read.
/// </summary>
public sealed record AnimationFileOptions
{
    /// <summary>
    /// Gets the name of the preset for a 3D file (<see cref="IWadModels.AnimationPresets"/>), or <see langword="null"/> for the one that fits the format. A file that WadTool has written needs the one for models of
    /// WadTool with the scale of the export.
    /// </summary>
    public string? Preset { get; init; }

    /// <summary>Gets the number that the animation of a <c>.trw</c> file will have. Such a file counts its next animations from there.</summary>
    public int Number { get; init; }
}

/// <summary>
/// An animation that was read from a file.
/// </summary>
/// <param name="Animation">The animation.</param>
public sealed record FileAnimation(MoveableAnimation Animation)
{
    /// <summary>
    /// Gets whether the file has all of an animation. A 3D file has only the name and the movement: the frame rate, the end, the boxes, the state changes and the commands are the ones of a new animation.
    /// </summary>
    public bool IsComplete { get; init; }

    /// <summary>Gets whether the state changes of a <c>.trw</c> file are damaged, so the animation has none.</summary>
    public bool HasLostStateChanges { get; init; }
}

/// <summary>
/// A mesh that is ready for the destination wad, read from a file or made from data.
/// Only WadTool implements it, and a later version can add members.
/// </summary>
public interface IWadMesh
{
    /// <summary>Gets the name of the mesh.</summary>
    string Name { get; }

    /// <summary>Gets the number of triangles and quads.</summary>
    int PolygonCount { get; }

    /// <summary>
    /// Copies the mesh into data, to look at what a file has or to change it before it goes into the wad (<see cref="IWadModels.CreateAsync"/>). A large mesh takes a moment.
    /// </summary>
    /// <returns>The data.</returns>
    ExtensionMesh Read();
}

/// <summary>
/// What an export wrote.
/// </summary>
/// <param name="AnimationCount">The number of animations in the file.</param>
/// <example>
/// Puts a model and everything that belongs to it into an archive:
/// <code>
/// ExportedModel exported = await models.ExportAsync(WadPlace.Destination, slot, file);
/// using ZipArchive archive = ZipFile.Open(file + ".zip", ZipArchiveMode.Create);
///
/// foreach (string written in exported.Files)
///     archive.CreateEntryFromFile(written, Path.GetFileName(written));
/// </code>
/// </example>
public sealed record ExportedModel(int AnimationCount)
{
    /// <summary>Gets the full paths of the files that were written: the model first, then the materials or the data that some formats keep in a file of their own, then the pictures.</summary>
    public IReadOnlyList<string> Files { get; init; } = [];

    /// <summary>Gets which of the chosen animations could not be written, as a text for the user, or <see langword="null"/> when all were.</summary>
    public string? Note { get; init; }

    /// <summary>
    /// Gets what the file does not hold of a moveable, or holds otherwise than the wad, as English sentences for the user: for example that the format has no place for the state changes, or that the meshes
    /// are those of its skin.
    /// </summary>
    public IReadOnlyList<string> Remarks { get; init; } = [];
}
