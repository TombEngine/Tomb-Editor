#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.GeometryIO;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.Notifications;

namespace WadTool.Operations;

/// <summary>
/// Reads meshes from 3D files and writes them, without the file dialogs and the settings window.
/// </summary>
internal static class WadMeshFiles
{
    private static readonly Logger logger = LogManager.GetCurrentClassLogger();

    /// <summary>Gets the animation preset that fits a file to offer.</summary>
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

    /// <summary>Reads the meshes of a 3D file merged into one mesh, and lets the exceptions of the importer through.</summary>
    /// <param name="wad">The wad that the mesh goes into, whose first texture is the placeholder of untextured polygons.</param>
    /// <param name="fileName">The file, whose extension chooses the importer.</param>
    /// <param name="settings">The settings.</param>
    /// <returns>The mesh, or <see langword="null"/> when the file has no mesh that could be read.</returns>
    public static WadMesh? Read(Wad2 wad, string fileName, IOGeometrySettings settings)
        => WadMeshImporter.ImportMerged(fileName, settings, wad.MeshTexInfosUnique.FirstOrDefault(), EngineSpec.OfOrUnknown(wad.GameVersion).Wads.UvMappedPageSize);

    /// <summary>Writes a mesh to a 3D file, with its textures next to it, and lets the exceptions of the exporter through.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="fullPath">The file, whose extension chooses the exporter.</param>
    /// <param name="settings">The settings.</param>
    /// <returns>The files that were written, the one with the mesh first, or <see langword="null"/> when the mesh is broken and the exporter could not write it.</returns>
    /// <exception cref="NotSupportedException">No exporter writes files of the extension.</exception>
    public static IReadOnlyList<string>? Write(WadMesh mesh, string fullPath, IOGeometrySettings settings)
    {
        var exporter = BaseGeometryExporter.CreateForFile(fullPath, settings, static _ => string.Empty);
        var model = WadMesh.PrepareForExport(fullPath, settings, mesh);

        return model is not null && exporter.ExportToFile(model, fullPath) ? ExportedFiles.List(fullPath, model.Materials.Select(static material => material.Path).Distinct()) : null;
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
                if (Write(mesh, fileName, settings) is null)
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
