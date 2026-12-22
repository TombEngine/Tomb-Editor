#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.LevelResources;

/// <summary>
/// The geometry files that rooms are exported to. It asks the user nothing and tells them how it went.
/// </summary>
/// <param name="editor">The editor whose level holds the rooms.</param>
internal sealed class RoomGeometryFiles(Editor editor)
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Writes rooms to a file. It may run on any thread: a file that cannot be written is told to the user and not thrown.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="exporter">The exporter of the format of the file.</param>
    /// <param name="fileName">The full path of the file.</param>
    public void Export(IEnumerable<Room> rooms, BaseGeometryExporter exporter, string fileName)
    {
        bool exportInWorldCoordinates = rooms.Count() > 1;
        var result = RoomGeometryExporter.ExportRooms(rooms, fileName, editor.Level, exportInWorldCoordinates);

        if (result.Errors.Count < 1)
        {
            IOModel resultModel = result.Model;
            string? writeError = null;
            bool isWritten = false;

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
                        editor.SendMessage("Room export successful with warnings: \n" + warningmessage, PopupType.Warning);
                    }
                    else
                        editor.SendMessage("Room export successful with multiple warnings.", PopupType.Warning);
                }
                else
                    editor.SendMessage("Room export successful.", PopupType.Info);
            }
            else
                editor.SendMessage("There was an error exporting room(s): \n" + (writeError ?? "The file could not be written."), PopupType.Error);
        }
        else
        {
            string errorMessage = "";
            result.Errors.ForEach((error) => { errorMessage += error + "\n"; });
            editor.SendMessage("There was an error exporting room(s): \n" + errorMessage, PopupType.Error);
        }
    }
}
