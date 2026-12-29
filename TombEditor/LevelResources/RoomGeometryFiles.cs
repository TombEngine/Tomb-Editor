#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Commands;

namespace TombEditor.LevelResources;

/// <summary>
/// The geometry files that rooms are exported to and imported from. It asks the user nothing and tells them how it went.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="notifications">Shows messages to the user.</param>
internal sealed class RoomGeometryFiles(LevelSession session, ILevelDocument document, EditorUndoManager history, INotificationService notifications)
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Writes rooms to a file. It may run on any thread: a file that cannot be written is told to the user and not thrown.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="exporter">The exporter of the format of the file.</param>
    /// <param name="fileName">The full path of the file.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Export(IEnumerable<Room> rooms, BaseGeometryExporter exporter, string fileName)
    {
        string? writeError = null;
        bool isWritten = false;
        RoomExportResult result;

        try
        {
            bool exportInWorldCoordinates = rooms.Count() > 1;
            result = RoomGeometryExporter.ExportRooms(rooms, fileName, session.Level, exportInWorldCoordinates);
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Unable to prepare the rooms for {0}.", fileName);

            return Fail(exception.Message);
        }

        if (result.Errors.Count < 1)
        {
            IOModel resultModel = result.Model;

            // The export runs on a thread of its own, where an exception that nothing catches would end the editor.
            try
            {
                isWritten = exporter.ExportToFile(resultModel, fileName);
            }
            catch (Exception exception)
            {
                s_logger.Error(exception, "Unable to write the exported rooms to {0}.", fileName);
                writeError = exception.Message;
            }

            if (isWritten)
            {
                if (result.Warnings.Count > 0)
                {
                    if (result.Warnings.Count < 5)
                    {
                        string warningmessage = "";
                        result.Warnings.ForEach(warning => warningmessage += warning + "\n");
                        notifications.NotifyOrClear("Room export successful with warnings: \n" + warningmessage, PopupType.Warning);
                    }
                    else
                        notifications.NotifyOrClear("Room export successful with multiple warnings.", PopupType.Warning);
                }
                else
                    notifications.NotifyOrClear("Room export successful.", PopupType.Info);

                return CommandEnd.Done;
            }

            return Fail(writeError ?? "The file could not be written.");
        }

        string errorMessage = "";
        result.Errors.ForEach((error) => { errorMessage += error + "\n"; });

        return Fail(errorMessage);
    }

    private CommandEnd Fail(string reason)
    {
        string message = "There was an error exporting room(s): \n" + reason;

        notifications.NotifyOrClear(message, PopupType.Error);

        return CommandEnd.Failed(message);
    }

    /// <summary>Adds the geometry of a file to the level and places it in the rooms that the names of its meshes tell.</summary>
    /// <param name="importedGeometryPath">The full path of the file.</param>
    /// <returns>How it ended. A failure is told to the user and not thrown.</returns>
    public CommandEnd Import(string importedGeometryPath)
    {
        // Add imported geometries
        try
        {
            var info = ImportedGeometryInfo.Default;
            info.Path = importedGeometryPath;
            info.Name = Path.GetFileNameWithoutExtension(importedGeometryPath);

            ImportedGeometry newObject = new ImportedGeometry();
            session.Level.Settings.ImportedGeometryUpdate(newObject, info);

            // One undo step of the geometry and its instances, also of what an import that fails leaves behind.
            using ResourceChangeScope undo = history.BeginResourceChange(settings => settings.ImportedGeometries.Add(newObject));

            session.Level.Settings.ImportedGeometries.Add(newObject);

            var model = newObject.LoadedModel ?? throw new InvalidOperationException("The geometry could not be loaded.", newObject.LoadException);

            // Translate the vertices to room's origin
            foreach (var mesh in model.Meshes)
            {
                // Find the room
                int roomIndex = int.Parse(mesh.Name.Split('_')[1]);
                var room = session.Level.Rooms[roomIndex];

                // Translate vertices
                for (int j = 0; j < mesh.Vertices.Count; j++)
                {
                    var vertex = mesh.Vertices[j];
                    vertex.Position.X -= room.WorldPos.X;
                    vertex.Position.Y -= room.WorldPos.Y;
                    vertex.Position.Z -= room.WorldPos.Z;
                    mesh.Vertices[j] = vertex;
                }
            }

            // Rebuild DirectX buffer
            model.UpdateBuffers();

            // Figure out the relevant rooms
            Dictionary<int, int> roomIndices = new Dictionary<int, int>();
            int meshIndex = 0;
            foreach (ImportedGeometryMesh mesh in model.Meshes)
            {
                int currentIndex = 0;
                do
                {
                    int roomIndexStart = mesh.Name.IndexOf(RoomGeometryExporter.RoomIdentifier, currentIndex, StringComparison.InvariantCultureIgnoreCase);
                    if (roomIndexStart < 0)
                        break;

                    int roomIndexEnd = roomIndexStart + RoomGeometryExporter.RoomIdentifier.Length;
                    while (roomIndexEnd < mesh.Name.Length && !char.IsWhiteSpace(mesh.Name[roomIndexEnd]))
                        ++roomIndexEnd;

                    string roomIndexStr = mesh.Name.Substring(roomIndexStart + RoomGeometryExporter.RoomIdentifier.Length, roomIndexEnd - (roomIndexStart + RoomGeometryExporter.RoomIdentifier.Length));
                    ushort roomIndex;
                    if (ushort.TryParse(roomIndexStr, out roomIndex))
                    {
                        roomIndices.Add(meshIndex, roomIndex);
                        meshIndex++;
                    }

                    currentIndex = roomIndexEnd;
                } while (currentIndex < mesh.Name.Length);
            }

            // Add rooms
            foreach (var pair in roomIndices)
            {
                Room room = session.Level.Rooms[pair.Value];
                var newImported = new ImportedGeometryInstance();
                newImported.Position = Vector3.Zero;
                newImported.Model = newObject;
                room.AddObject(session.Level, newImported);
                undo.AddCompanion(new AddRemoveObjectUndoInstance(history, newImported, true));
            }

            return CommandEnd.Done;
        }
        catch (Exception exc)
        {
            s_logger.Error(exc.Message);

            const string message = "Unable to import rooms from geometry.";

            notifications.NotifyOrClear(message, PopupType.Error);

            return CommandEnd.Failed(message);
        }
        finally
        {
            // An import that fails may leave its geometry in the level too, so the level counts as changed either way.
            document.AnnounceLoadedImportedGeometriesChange();
        }
    }
}
