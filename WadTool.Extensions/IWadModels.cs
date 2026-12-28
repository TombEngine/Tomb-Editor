using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// Reads meshes from 3D files and writes the models of the open wads to them. It can be used on any thread, and it works in the background: WadTool stays usable, and nothing asks the user.
/// </summary>
/// <remarks>
/// A preset says how the axes, the scale and the textures of a file are read or written. They are those of the import and export windows, and their names are what the user sees there. The path of
/// a file can have only characters that the 3D libraries can handle, as in the windows.
/// </remarks>
public interface IWadModels
{
    /// <summary>Gets the names of the presets for <see cref="ReadAsync"/>. The first one is the default.</summary>
    IReadOnlyList<string> ImportPresets { get; }

    /// <summary>Gets the names of the presets for <see cref="ExportAsync"/>. The first one is the default.</summary>
    IReadOnlyList<string> ExportPresets { get; }

    /// <summary>
    /// Reads the meshes of a file as one mesh for the destination wad. The wad does not change: <see cref="IWadEdit.SetMesh"/> puts the mesh into it.
    /// </summary>
    /// <param name="file">The full path of the file. Its extension names the format.</param>
    /// <param name="preset">The name of the preset, or <see langword="null"/> for the default.</param>
    /// <returns>The mesh.</returns>
    /// <exception cref="ArgumentException">No such preset exists, or the format or the path is not one that WadTool can read.</exception>
    /// <exception cref="InvalidOperationException">No destination wad is open, or the file has no mesh that could be read.</exception>
    Task<IWadMesh> ReadAsync(string file, string? preset = null);

    /// <summary>
    /// Writes a moveable or a static to a file, as it is when the method is called. An existing file is replaced.
    /// </summary>
    /// <param name="place">The wad.</param>
    /// <param name="slot">The slot of the object.</param>
    /// <param name="file">The full path of the file. Its extension names the format, and only some formats take the animations of a moveable.</param>
    /// <param name="preset">The name of the preset, or <see langword="null"/> for the default.</param>
    /// <returns>What the file has.</returns>
    /// <exception cref="ArgumentException">The slot is empty or has nothing to write, no such preset exists, or the format or the path is not one that WadTool can write.</exception>
    /// <exception cref="InvalidOperationException">No wad is open in the place, or the file could not be written.</exception>
    Task<ExportedModel> ExportAsync(WadPlace place, WadSlot slot, string file, string? preset = null);
}

/// <summary>
/// A mesh that was read from a file.
/// </summary>
public interface IWadMesh
{
    /// <summary>Gets the name of the mesh in the file.</summary>
    string Name { get; }

    /// <summary>Gets the number of triangles and quads.</summary>
    int PolygonCount { get; }
}

/// <summary>
/// What an export wrote.
/// </summary>
/// <param name="AnimationCount">The number of animations in the file.</param>
/// <param name="Note">What could not be written, as a text for the user, or an empty text.</param>
public sealed record ExportedModel(int AnimationCount, string Note = "");
