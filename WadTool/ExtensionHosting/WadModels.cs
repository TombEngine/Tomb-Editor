#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.GeometryIO;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.ModelFiles;
using TombLib.Workbench.Threading;
using WadTool.Extensions;
using WadTool.Operations;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Reads and writes 3D files for the extensions. What it needs of a wad is taken on the UI thread, and the work with the file runs on the thread pool.
/// </summary>
/// <param name="content">Finds the open wads and their objects.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to read the wads on the thread of the caller.</param>
public sealed class WadModels(WadContentService content, IUiDispatcher? dispatcher = null) : IWadModels
{
    /// <inheritdoc />
    public IReadOnlyList<string> ImportPresets { get; } = GetNames(IOSettingsPresets.GeometryImportSettingsPresets);

    /// <inheritdoc />
    public IReadOnlyList<string> ExportPresets { get; } = GetNames(IOSettingsPresets.GeometryExportSettingsPresets);

    /// <inheritdoc />
    public async Task<IWadMesh> ReadAsync(string file, ModelFileOptions? options = null, CancellationToken cancellationToken = default)
    {
        CheckFile(file, BaseGeometryImporter.FileExtensions);

        // Faces without a texture are kept, as in the import window.
        IOGeometrySettings settings = GetSettings(IOSettingsPresets.GeometryImportSettingsPresets, options?.Preset) with { ImportWadMesh = true, ProcessUntexturedGeometry = true };
        (TextureArea placeholder, int pageSize) = await dispatcher.RunOnUiThreadAsync(PrepareImport, cancellationToken);

        // The library that reads the file cannot stop, so only the caller goes on.
        WadMesh? mesh = await Task.Run(() => WadMeshImporter.ImportMerged(file, settings, placeholder, pageSize), cancellationToken).WaitAsync(cancellationToken);

        return mesh is null or { Polys.Count: 0 } ? throw new InvalidOperationException($"No mesh could be read from \"{file}\".") : new ReadMesh(mesh, pageSize);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<IWadMesh>> CreateAsync(IReadOnlyList<ExtensionMesh> meshes, CancellationToken cancellationToken = default)
    {
        (WadMeshWriter writer, int pageSize) = await dispatcher.RunOnUiThreadAsync(PrepareWriter, cancellationToken);

        return await Task.Run(() => Create(meshes, writer, pageSize, cancellationToken), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ExportedModel> ExportAsync(WadPlace place, WadSlot slot, string file, ModelFileOptions? options = null, CancellationToken cancellationToken = default)
    {
        IOGeometrySettings settings = GetSettings(IOSettingsPresets.GeometryExportSettingsPresets, options?.Preset) with { Export = true };
        Func<ExportedModel> export = await dispatcher.RunOnUiThreadAsync(() => PrepareExport(WadPlaces.GetArea(place), slot, file, settings), cancellationToken);

        return await Task.Run(export, cancellationToken);
    }

    /// <summary>
    /// Gets the size of the largest picture that the faces of a mesh can share in the engine of a wad.
    /// </summary>
    /// <param name="wad">The wad.</param>
    /// <returns>The width and height.</returns>
    internal static int GetPageSize(Wad2 wad)
        => EngineSpec.OfOrUnknown(wad.GameVersion).Wads.UvMappedPageSize;

    private (TextureArea Placeholder, int PageSize) PrepareImport()
    {
        Wad2 wad = content.RequireWad(WadArea.Destination);

        return (wad.MeshTexInfosUnique.FirstOrDefault(), GetPageSize(wad));
    }

    private static ReadMesh[] Create(IReadOnlyList<ExtensionMesh> meshes, WadMeshWriter writer, int pageSize, CancellationToken cancellationToken)
    {
        var made = new ReadMesh[meshes.Count];

        for (int i = 0; i < made.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            made[i] = new ReadMesh(writer.Create(meshes[i]), pageSize);
        }

        return made;
    }

    private (WadMeshWriter Writer, int PageSize) PrepareWriter()
    {
        Wad2 wad = content.RequireWad(WadArea.Destination);
        (TextureArea placeholder, int pageSize) = PrepareImport();

        return (new WadMeshWriter(placeholder, pageSize, wad.MeshTexturesUnique), pageSize);
    }

    private Func<ExportedModel> PrepareExport(WadArea area, WadSlot slot, string file, IOGeometrySettings settings)
    {
        switch (content.RequireObject(area, WadSlots.GetId(slot)))
        {
            case WadMoveable { Bones.Count: > 0 } moveable:
                CheckFile(file, MoveableFile.FileExtensions);

                Func<ModelExportOutcome> write = WadModelFiles.Prepare(content.RequireWad(area), moveable, moveable.Animations, file, settings);

                return () =>
                {
                    ModelExportOutcome outcome = write();

                    return new ExportedModel(outcome.AnimationCount) { Note = outcome.SkippedNote };
                };

            case WadStatic wadStatic:
                CheckFile(file, BaseGeometryExporter.FileExtensions);

                WadMesh mesh = wadStatic.Mesh.Clone();

                return () => WadMeshFiles.Write(mesh, file, settings) ? new ExportedModel(0) : throw new InvalidOperationException("The mesh is broken and cannot be exported.");

            default:
                throw new ArgumentException("The slot has nothing that a 3D file can hold.", nameof(slot));
        }
    }

    private static void CheckFile(string file, IReadOnlyList<FileFormat> formats)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);

        if (!formats.Matches(file))
            throw new ArgumentException($"The format of \"{file}\" is not one of {string.Join(", ", formats.SelectMany(static format => format.Extensions))}.", nameof(file));

        if (!file.IsANSI())
            throw new ArgumentException($"The path \"{file}\" has characters that the 3D libraries cannot handle.", nameof(file));
    }

    private static IOGeometrySettings GetSettings(IReadOnlyList<IOGeometrySettingsPreset> presets, string? preset)
        => preset is null
            ? presets[0].Settings
            : presets.FirstOrDefault(known => known.Name == preset)?.Settings ?? throw new ArgumentException($"There is no preset \"{preset}\".", nameof(preset));

    private static string[] GetNames(IEnumerable<IOGeometrySettingsPreset> presets)
        => [.. presets.Select(static preset => preset.Name)];
}
