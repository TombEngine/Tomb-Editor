#nullable enable

using TombEditor.Documents;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombLib.Workbench.Settings;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Geometry and Sectors commands as the commands, the menus and the 3D view run them for the user: a new portal resets the selection and the tool action.
/// </summary>
/// <param name="session">The level session whose level the cores change.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="settings">Gives the options of the user.</param>
/// <param name="rebuild">Rebuilds the geometry of rooms.</param>
/// <param name="portals">Makes the portals.</param>
public sealed class UserSectorServices(LevelSession session, EditorUndoManager history, ILevelDocument document, ISettings settings, RoomRebuild rebuild, RoomPortals portals)
    : SectorServices(session, history, document, settings, rebuild, portals, selectResults: true);
