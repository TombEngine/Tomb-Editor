#nullable enable

using Nickelony.Toolkit.Commands;
using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.GeometryIO;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using WadTool.Notifications;

namespace WadTool.Operations;

/// <summary>
/// Imports meshes from 3D files and exports them, without the file dialogs and the settings window: the cores of the mesh commands. The settings are a preset of the window, by its name.
/// </summary>
internal static class WadMeshFiles
{
    private static readonly Logger logger = LogManager.GetCurrentClassLogger();

    /// <summary>Finds an import preset of the 3D window.</summary>
    /// <param name="name">The name, or <see langword="null"/> for the default.</param>
    /// <param name="lastUsed">The name of the preset that the user used last, which is the default when it is a preset of the list.</param>
    /// <param name="scale">World units per unit of the file, or <see langword="null"/> for the scale of the preset.</param>
    /// <returns>The settings of the preset, for a wad mesh.</returns>
    /// <exception cref="ArgumentException">No preset has the name, or the scale is not a number above 0.</exception>
    public static IOGeometrySettings GetImportSettings(string? name, string? lastUsed, float? scale = null)
    {
        if (scale is { } given && (!float.IsFinite(given) || given <= 0.0f))
            throw new ArgumentException("The scale is a number above 0, not " + given.ToString(CultureInfo.InvariantCulture) + ".");

        var settings = FindPreset(IOSettingsPresets.GeometryImportSettingsPresets, name, lastUsed, "import").Settings with { ImportWadMesh = true, ProcessUntexturedGeometry = true };

        return scale is { } units ? settings with { Scale = units } : settings;
    }

    /// <summary>Names the axes on which an import changes the sign, after it swapped axes.</summary>
    /// <param name="settings">The settings of the import.</param>
    /// <returns>The axes of the wad: x, y and z, or fewer.</returns>
    public static IReadOnlyList<string> GetMirroredAxes(IOGeometrySettings settings)
    {
        (bool Flips, string Axis)[] axes = [(settings.FlipX, "x"), (settings.FlipY, "y"), (settings.FlipZ, "z")];

        return [.. axes.Where(static axis => axis.Flips).Select(static axis => axis.Axis)];
    }

    /// <summary>Finds an export preset of the 3D window.</summary>
    /// <param name="name">The name, or <see langword="null"/> for the default.</param>
    /// <param name="lastUsed">The name of the preset that the user used last, which is the default when it is a preset of the list.</param>
    /// <returns>The settings of the preset.</returns>
    /// <exception cref="ArgumentException">No preset has the name.</exception>
    public static IOGeometrySettings GetExportSettings(string? name, string? lastUsed)
        => FindPreset(IOSettingsPresets.GeometryExportSettingsPresets, name, lastUsed, "export").Settings with { Export = true };

    /// <summary>Finds an animation preset of the 3D window.</summary>
    /// <param name="name">The name, or <see langword="null"/> for the default.</param>
    /// <param name="lastUsed">The name of the preset that the user used last, which is the default when it is a preset of the list.</param>
    /// <returns>The settings of the preset.</returns>
    /// <exception cref="ArgumentException">No preset has the name.</exception>
    public static IOGeometrySettings GetAnimationSettings(string? name, string? lastUsed)
        => FindPreset(IOSettingsPresets.AnimationSettingsPresets, name, lastUsed, "animation").Settings;

    /// <summary>Gets the animation preset that fits a file when the user or the agent chose none.</summary>
    /// <param name="path">The file.</param>
    /// <param name="lastUsed">The name of the preset that the user used last.</param>
    /// <returns>
    /// The last one, or for a glTF file one that follows the axes of the file: the format has one direction for up, for which the older presets read the rotations about the wrong axes.
    /// </returns>
    public static string? GetDefaultAnimationPreset(string path, string? lastUsed)
    {
        bool isGltf = Path.GetExtension(path).ToLowerInvariant() is ".gltf" or ".glb";
        var fitting = IOSettingsPresets.AnimationSettingsPresets.Where(static preset => preset.Settings.RotationsFollowAxes).Select(static preset => preset.Name).ToList();

        return isGltf && !fitting.Contains(lastUsed ?? string.Empty) ? fitting[0] : lastUsed;
    }

    /// <summary>Checks that a 3D file can be imported.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The full path.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The path is not a full path to a file that exists.</exception>
    /// <exception cref="ArgumentException">The file is of a format that the importer does not read, or has a path that the importer cannot read.</exception>
    public static string RequireImportable(string? path)
    {
        string fullPath = AgentFilePaths.RequireExistingFile(path, "3D file");

        RequireFormat(fullPath, BaseGeometryImporter.FileExtensions, "import");
        RequireAnsiPath(fullPath);

        return fullPath;
    }

    /// <summary>Checks that a 3D file can be written.</summary>
    /// <param name="path">The file.</param>
    /// <param name="overwrite">Whether an existing file may be replaced.</param>
    /// <returns>The full path.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The path is not a full path, its folder is missing, or the file exists without <paramref name="overwrite"/>.</exception>
    /// <exception cref="ArgumentException">The format of the file cannot be written, or the exporters cannot handle its path.</exception>
    public static string RequireExportable(string? path, bool overwrite)
    {
        string fullPath = AgentFilePaths.RequireWritablePath(path, "3D file");

        RequireFormat(fullPath, BaseGeometryExporter.FileExtensions, "export");
        RequireAnsiPath(fullPath);
        AgentFilePaths.RequireFreeOrOverwrite(fullPath, overwrite);

        return fullPath;
    }

    /// <summary>Imports the meshes of a 3D file merged into one mesh.</summary>
    /// <param name="wad">The wad that the mesh goes into, whose first texture is the placeholder of untextured polygons.</param>
    /// <param name="fullPath">The file.</param>
    /// <param name="settings">The settings.</param>
    /// <returns>The mesh.</returns>
    /// <exception cref="InvalidOperationException">The file has no mesh that could be read.</exception>
    public static WadMesh Import(Wad2 wad, string fullPath, IOGeometrySettings settings)
    {
        WadMesh? mesh;

        try
        {
            mesh = Read(wad, fullPath, settings);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidOperationException("The 3D file could not be imported: " + exception.Message, exception);
        }

        return mesh ?? throw new InvalidOperationException("The 3D file has no mesh that could be imported; check that its format is supported, that it is textured and that its texture files are there.");
    }

    /// <summary>Reads the meshes of a 3D file merged into one mesh, and lets the exceptions of the importer through.</summary>
    /// <param name="wad">The wad that the mesh goes into, whose first texture is the placeholder of untextured polygons.</param>
    /// <param name="fileName">The file, whose extension chooses the importer.</param>
    /// <param name="settings">The settings.</param>
    /// <returns>The mesh, or <see langword="null"/> when the file has no mesh that could be read.</returns>
    public static WadMesh? Read(Wad2 wad, string fileName, IOGeometrySettings settings)
        => WadMeshImporter.ImportMerged(fileName, settings, wad.MeshTexInfosUnique.FirstOrDefault(), EngineSpec.OfOrUnknown(wad.GameVersion).Wads.UvMappedPageSize);

    /// <summary>Writes a mesh to a 3D file, with its textures next to it.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="fullPath">The file.</param>
    /// <param name="settings">The settings.</param>
    /// <exception cref="InvalidOperationException">The mesh could not be written.</exception>
    public static void Export(WadMesh mesh, string fullPath, IOGeometrySettings settings)
    {
        bool written;

        try
        {
            written = Write(mesh, fullPath, settings);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidOperationException("The mesh could not be exported: " + exception.Message, exception);
        }

        if (!written)
            throw new InvalidOperationException("The mesh is broken and cannot be exported; replace it with another.");
    }

    /// <summary>Writes a mesh to a 3D file, with its textures next to it, and lets the exceptions of the exporter through.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="fullPath">The file, whose extension chooses the exporter.</param>
    /// <param name="settings">The settings.</param>
    /// <returns><see langword="false"/> when the mesh is broken and the exporter could not write it.</returns>
    /// <exception cref="NotSupportedException">No exporter writes files of the extension.</exception>
    public static bool Write(WadMesh mesh, string fullPath, IOGeometrySettings settings)
    {
        var exporter = BaseGeometryExporter.CreateForFile(fullPath, settings, static _ => string.Empty);
        var model = WadMesh.PrepareForExport(fullPath, settings, mesh);

        return model is not null && exporter.ExportToFile(model, fullPath);
    }

    private static IOGeometrySettingsPreset FindPreset(IReadOnlyList<IOGeometrySettingsPreset> presets, string? name, string? lastUsed, string what)
    {
        if (string.IsNullOrWhiteSpace(name))
            return presets.FirstOrDefault(preset => string.Equals(preset.Name, lastUsed, StringComparison.Ordinal)) ?? presets[0];

        return presets.FirstOrDefault(preset => string.Equals(preset.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException("No " + what + " preset is named \"" + name + "\"; the presets are " + string.Join(", ", presets.Select(static preset => "\"" + preset.Name + "\"")) + ".");
    }

    private static void RequireFormat(string fullPath, IReadOnlyList<FileFormat> formats, string what)
    {
        string extension = Path.GetExtension(fullPath).TrimStart('.');

        if (!formats.Any(format => format.Extensions.Any(candidate => string.Equals(candidate, extension, StringComparison.OrdinalIgnoreCase))))
            throw new ArgumentException("The 3D " + what + " does not handle ." + extension + " files; it handles " + string.Join(", ", formats.SelectMany(static format => format.Extensions).Select(static candidate => "." + candidate)) + ".");
    }

    /// <summary>Checks that the 3D importers and exporters can handle a path: they read and write their paths with a narrow character set, and the window refuses other paths in the same way.</summary>
    /// <param name="fullPath">The path.</param>
    /// <exception cref="ArgumentException">The path has other characters.</exception>
    public static void RequireAnsiPath(string fullPath)
    {
        if (!fullPath.IsANSI())
            throw new ArgumentException("The path \"" + fullPath + "\" has characters that the 3D importers and exporters cannot handle; use a path of plain letters, digits and punctuation.");
    }

    /// <summary>
    /// Writes a mesh to a 3D file on the thread pool, so that a large mesh does not hold up the window, and reports a broken mesh or a
    /// failed export to the user through the synchronization context of the calling thread, which the messages of the tool need.
    /// </summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="notifications">The notifications of the window that started the export, which show the messages.</param>
    /// <param name="fileName">The file, whose extension chooses the exporter.</param>
    /// <param name="settings">The export settings.</param>
    /// <returns>The export, which completes after the report is posted and never fails.</returns>
    /// <exception cref="InvalidOperationException">The calling thread has no synchronization context.</exception>
    public static Task ExportInBackground(WadMesh mesh, INotificationService notifications, string fileName, IOGeometrySettings settings)
    {
        SynchronizationContext context = SynchronizationContext.Current
            ?? throw new InvalidOperationException("A mesh export must start on a thread with a synchronization context, such as the UI thread.");

        return Task.Run(() =>
        {
            try
            {
                if (!Write(mesh, fileName, settings))
                    context.Post(_ => notifications.Notify("Selected mesh is broken and can't be exported.\nPlease replace this mesh with another.", PopupType.None), null);
            }
            catch (Exception ex)
            {
                context.Post(_ => ReportExportError(notifications, ex), null);
            }
        });
    }

    /// <summary>Tells the user that a mesh export failed, and logs the exception.</summary>
    /// <param name="notifications">The notifications of the window that started the export.</param>
    /// <param name="exception">The failure.</param>
    public static void ReportExportError(INotificationService notifications, Exception exception)
    {
        logger.Error(exception, "Exporting a mesh to a 3D file failed.");
        notifications.Notify("There was an error exporting 3D model.\nException: " + exception.Message, PopupType.Error);
    }
}
