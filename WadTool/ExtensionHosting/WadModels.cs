#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.IO;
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
using TombLib.Wad.AnimationFiles;
using TombLib.Wad.ModelFiles;
using TombLib.Workbench.Threading;
using WadTool.Extensions;
using WadTool.Operations;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Reads and writes 3D files for the extensions. What it needs of a wad is taken on the UI thread, and the work with the file runs on the thread pool.
/// </summary>
/// <param name="content">Finds the open wads and their objects.</param>
/// <param name="configuration">Remembers the presets that the user took last.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to read the wads on the thread of the caller.</param>
public sealed class WadModels(WadContentService content, Configuration configuration, IUiDispatcher? dispatcher = null) : IWadModels
{
    /// <inheritdoc />
    public IReadOnlyList<string> ImportPresets { get; } = GetNames(IOSettingsPresets.GeometryImportSettingsPresets);

    /// <inheritdoc />
    public IReadOnlyList<string> ExportPresets { get; } = GetNames(IOSettingsPresets.GeometryExportSettingsPresets);

    /// <inheritdoc />
    public IReadOnlyList<string> AnimationPresets { get; } = GetNames(IOSettingsPresets.AnimationSettingsPresets);

    /// <inheritdoc />
    public Task<ModelPresets> ReadPresetsAsync(CancellationToken cancellationToken = default)
        => dispatcher.RunOnUiThreadAsync(
            () => new ModelPresets
            {
                Import = Read(IOSettingsPresets.GeometryImportSettingsPresets, configuration.GeometryIO_LastUsedGeometryImportPresetName),
                Export = Read(IOSettingsPresets.GeometryExportSettingsPresets, configuration.GeometryIO_LastUsedGeometryExportPresetName),
                Animations = Read(IOSettingsPresets.AnimationSettingsPresets, configuration.GeometryIO_LastUsedAnimationPresetName)
            },
            cancellationToken);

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
        IOGeometrySettings settings = GetExportSettings(options);
        Func<ExportedModel> export = await dispatcher.RunOnUiThreadAsync(() => PrepareExport(WadPlaces.GetArea(place), slot, file, settings, options?.Animations), cancellationToken);

        return await Task.Run(export, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ExportedModel> ExportAsync(IWadMesh mesh, string file, ModelFileOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (mesh is not ReadMesh read)
            throw new ArgumentException("The mesh is not one that WadTool has read or made.", nameof(mesh));

        return await Task.Run(PrepareExport(read.Mesh, file, GetExportSettings(options)), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<FileAnimation>> ReadAnimationsAsync(string file, AnimationFileOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new AnimationFileOptions();

        bool isModel = !IsFormat(file, ".anim") && !IsFormat(file, ".trw");
        CheckFile(file, BaseGeometryImporter.AnimationFileExtensions, isModel);

        IOGeometrySettings settings = GetSettings(IOSettingsPresets.AnimationSettingsPresets, options.Preset ?? WadMeshFiles.GetDefaultAnimationPreset(file, null));

        // The library that reads a 3D file cannot stop, so only the caller goes on.
        return await Task.Run(() => ReadAnimations(file, settings, options.Number, isModel), cancellationToken).WaitAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task ExportAnimationAsync(WadPlace place, WadSlot slot, int animation, string file, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);

        if (!IsFormat(file, ".anim"))
            throw new ArgumentException($"\"{file}\" is no .anim file.", nameof(file));

        WadArea area = WadPlaces.GetArea(place);
        WadAnimation copy = await dispatcher.RunOnUiThreadAsync(
            () => content.RequireObject(area, WadSlots.GetId(slot)) is WadMoveable moveable ? RequireAnimation(moveable, animation).Clone() : throw new ArgumentException("The slot has no animations.", nameof(slot)), cancellationToken);

        if (!await Task.Run(() => WadAnimationFiles.WriteXml(copy, file), cancellationToken))
            throw new InvalidOperationException($"\"{file}\" could not be written. The log says why.");
    }

    /// <inheritdoc />
    public async Task ExportPictureAsync(ExtensionPicture picture, string file, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);

        if (!IsFormat(file, ".png"))
            throw new ArgumentException($"\"{file}\" is no .png file.", nameof(file));

        try
        {
            await Task.Run(() => WadMeshWriter.CreateImage(picture).SaveToFile(file), cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException($"\"{file}\" could not be written: {exception.Message}", exception);
        }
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

    private Func<ExportedModel> PrepareExport(WadArea area, WadSlot slot, string file, IOGeometrySettings settings, IReadOnlyList<int>? animations)
    {
        switch (content.RequireObject(area, WadSlots.GetId(slot)))
        {
            case WadMoveable { Bones.Count: > 0 } moveable:
                CheckFile(file, MoveableFile.FileExtensions);

                Wad2 wad = content.RequireWad(area);
                IReadOnlyList<WadAnimation> written = animations is null ? moveable.Animations : [.. animations.Select(number => RequireAnimation(moveable, number))];
                IReadOnlyList<string> remarks = WadModelFiles.Describe(wad, moveable, file, written.Count > 0);
                Func<ModelExportOutcome> write = WadModelFiles.Prepare(wad, moveable, written, file, settings);

                return () =>
                {
                    ModelExportOutcome outcome = write();

                    return new ExportedModel(outcome.AnimationCount) { Files = outcome.Files, Note = outcome.SkippedNote, Remarks = remarks };
                };

            case WadStatic wadStatic:
                return PrepareExport(wadStatic.Mesh.Clone(), file, settings);

            default:
                throw new ArgumentException("The slot has nothing that a 3D file can hold.", nameof(slot));
        }
    }

    private static Func<ExportedModel> PrepareExport(WadMesh mesh, string file, IOGeometrySettings settings)
    {
        CheckFile(file, BaseGeometryExporter.FileExtensions);

        return () =>
        {
            IReadOnlyList<string>? files;

            try
            {
                files = WadMeshFiles.Write(mesh, file, settings);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                throw new InvalidOperationException("The mesh could not be exported: " + exception.Message, exception);
            }

            return new ExportedModel(0) { Files = files ?? throw new InvalidOperationException("The mesh is broken and cannot be exported.") };
        };
    }

    private static IReadOnlyList<FileAnimation> ReadAnimations(string file, IOGeometrySettings settings, int number, bool isModel)
    {
        IEnumerable<WadAnimation> animations;
        bool hasLostStateChanges = false;

        try
        {
            if (isModel)
                animations = (WadAnimationFiles.ReadModelAnimations(file, settings) ?? []).Select(AnimationFile.FromModel);
            else if (IsFormat(file, ".trw"))
            {
                TrwAnimation trw = WadAnimationFiles.ReadTrw(file, number);

                (animations, hasLostStateChanges) = ([trw.Animation], trw.StateChangesDropped);
            }
            else
                animations = [WadAnimationFiles.ReadXml(file)];
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidOperationException($"\"{file}\" could not be read: {exception.Message}", exception);
        }

        FileAnimation[] read = [.. animations.Where(static animation => animation.KeyFrames.Count > 0).Select(animation => new FileAnimation(WadObjectReader.Read(animation)) { IsComplete = !isModel, HasLostStateChanges = hasLostStateChanges })];

        return read.Length > 0 ? read : throw new InvalidOperationException($"\"{file}\" has no animation with key frames.");
    }

    private static WadAnimation RequireAnimation(WadMoveable moveable, int number)
        => moveable.Animations.ElementAtOrDefault(number) ?? throw new ArgumentException($"The moveable has no animation {number}.", nameof(number));

    private static bool IsFormat(string file, string extension)
        => Path.GetExtension(file).Equals(extension, StringComparison.OrdinalIgnoreCase);

    private static void CheckFile(string file, IReadOnlyList<FileFormat> formats, bool isModel = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);

        if (!formats.Matches(file))
            throw new ArgumentException($"The format of \"{file}\" is not one of {string.Join(", ", formats.SelectMany(static format => format.Extensions))}.", nameof(file));

        if (isModel && !file.IsANSI())
            throw new ArgumentException($"The path \"{file}\" has characters that the 3D libraries cannot handle.", nameof(file));
    }

    private static IOGeometrySettings GetExportSettings(ModelFileOptions? options)
        => GetSettings(IOSettingsPresets.GeometryExportSettingsPresets, options?.Preset) with { Export = true };

    private static IOGeometrySettings GetSettings(IReadOnlyList<IOGeometrySettingsPreset> presets, string? preset)
        => preset is null
            ? presets[0].Settings
            : presets.FirstOrDefault(known => known.Name == preset)?.Settings ?? throw new ArgumentException($"There is no preset \"{preset}\".", nameof(preset));

    private static IReadOnlyList<ModelPreset> Read(IEnumerable<IOGeometrySettingsPreset> presets, string? lastUsed) =>
    [
        .. presets.Select(preset => new ModelPreset(preset.Name)
        {
            Scale = preset.Settings.Scale,
            SwapsXY = preset.Settings.SwapXY,
            SwapsXZ = preset.Settings.SwapXZ,
            SwapsYZ = preset.Settings.SwapYZ,
            MirrorsX = preset.Settings.FlipX,
            MirrorsY = preset.Settings.FlipY,
            MirrorsZ = preset.Settings.FlipZ,
            TurnsFollowAxes = preset.Settings.RotationsFollowAxes,
            IsLastUsed = preset.Name == lastUsed
        })
    ];

    private static string[] GetNames(IEnumerable<IOGeometrySettingsPreset> presets)
        => [.. presets.Select(static preset => preset.Name)];
}
