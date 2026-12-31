#nullable enable

using Microsoft.Win32;
using NLog;
using System;
using TombLib.GeometryIO;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using WadTool.Notifications;
using WadTool.Operations;

namespace WadTool.Services;

/// <summary>
/// The import and the export of a mesh in the mesh, static and skeleton editors: asks for the file and for the settings of the 3D window, runs the core of <see cref="WadMeshFiles"/> and tells
/// the editor what went wrong.
/// </summary>
public static class MeshFilePrompts
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Asks for a 3D file and its import settings, and reads its meshes merged into one mesh.</summary>
    /// <param name="wad">The wad that the mesh goes into: the dialog starts in its folder, and its first texture is the placeholder of untextured polygons.</param>
    /// <param name="configuration">The configuration, which remembers the preset that was used last.</param>
    /// <param name="notifications">The notifications of the editor, which show a failure.</param>
    /// <param name="owner">The owner of the dialogs.</param>
    /// <returns>The mesh, or <see langword="null"/> when the user canceled or the file could not be read.</returns>
    public static WadMesh? Import(Wad2? wad, Configuration configuration, INotificationService notifications, IWindowOwner owner)
    {
        if (wad is null)
        {
            notifications.Notify("You must have a wad opened", PopupType.Error);
            return null;
        }

        if (AskFileToImport(wad, owner) is not { } fileName)
            return null;

        try
        {
            if (GeometrySettingsPrompt.Ask(IOSettingsPresets.GeometryImportSettingsPresets, new() { ImportWadMesh = true }, configuration.GeometryIO_LastUsedGeometryImportPresetName, owner) is not { } chosen)
                return null;

            configuration.GeometryIO_LastUsedGeometryImportPresetName = chosen.Preset;

            // A flag which allows to import untextured meshes.
            var settings = chosen.Settings with { ProcessUntexturedGeometry = true };

            if (WadMeshFiles.Read(wad, fileName, settings) is not { } mesh)
            {
                notifications.Notify("Error loading 3D model. Check that the file format \n" +
                                    "is supported, meshes are textured and texture file is present.", PopupType.Error);
                return null;
            }

            return mesh;
        }
        catch (Exception ex)
        {
            s_logger.Warn(ex, "Unable to import the mesh of '{0}'.", fileName);
            notifications.Notify("There was an error importing 3D model.\nException: " + ex.Message, PopupType.Error);
            return null;
        }
    }

    /// <summary>Asks for a 3D file and its export settings, and writes a mesh to it on the thread pool (<see cref="WadMeshFiles.ExportInBackground"/>).</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="wad">The wad of the mesh, whose folder the dialog starts in, or <see langword="null"/>.</param>
    /// <param name="configuration">The configuration, which remembers the preset that was used last.</param>
    /// <param name="notifications">The notifications of the editor, which show a broken mesh or a failure.</param>
    /// <param name="owner">The owner of the dialogs.</param>
    public static void Export(WadMesh mesh, Wad2? wad, Configuration configuration, INotificationService notifications, IWindowOwner owner)
    {
        if (AskFileToExport(mesh, wad, owner) is not { } fileName)
            return;

        try
        {
            if (GeometrySettingsPrompt.Ask(IOSettingsPresets.GeometryExportSettingsPresets, new() { Export = true }, configuration.GeometryIO_LastUsedGeometryExportPresetName, owner) is not { } chosen)
                return;

            configuration.GeometryIO_LastUsedGeometryExportPresetName = chosen.Preset;

            _ = WadMeshFiles.ExportInBackground(mesh, notifications, fileName, chosen.Settings);
        }
        catch (Exception ex)
        {
            WadMeshFiles.ReportExportError(notifications, ex);
        }
    }

    // The importers and exporters handle only paths of a narrow character set, so the dialog asks again until the path is one of those.
    private static string? AskFileToImport(Wad2 wad, IWindowOwner owner)
    {
        while (true)
        {
            var dialog = new OpenFileDialog
            {
                Title = "Select a 3D file that you want to see imported",
                InitialDirectory = PathC.GetDirectoryNameTry(wad.FileName),
                Filter = BaseGeometryImporter.FileExtensions.GetFilter()
            };

            if (dialog.ShowDialog(owner) != true)
                return null;

            if (dialog.FileName.IsANSI())
                return dialog.FileName;

            UserDialogs.NonANSIFilePathError(owner);
        }
    }

    private static string? AskFileToExport(WadMesh mesh, Wad2? wad, IWindowOwner owner)
    {
        while (true)
        {
            var dialog = new SaveFileDialog
            {
                Title = "Export mesh",
                InitialDirectory = PathC.GetDirectoryNameTry(wad?.FileName),
                Filter = BaseGeometryExporter.FileExtensions.GetFilter(true),
                AddExtension = true,
                DefaultExt = "obj",
                FileName = mesh.Name
            };

            if (dialog.ShowDialog(owner) != true)
                return null;

            if (dialog.FileName.IsANSI())
                return dialog.FileName;

            UserDialogs.NonANSIFilePathError(owner);
        }
    }
}
