#nullable enable

using System;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>The bodies of the interactive commands that change the selected portal, which the Sectors group claims. Without a selected portal they ask for one.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="portals">Changes portals.</param>
internal sealed class PortalInteractiveCommands(LevelSession session, ISelectionService selection, INotificationService notifications, RoomPortals portals)
{
    /// <summary>Sets the opacity of the selected portal.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="opacity">The opacity.</param>
    public static void SetOpacity(Editor editor, PortalOpacity opacity)
        => For(editor).SetOpacity(opacity);

    /// <summary>Sets the opacity of the selected portal.</summary>
    /// <param name="opacity">The opacity.</param>
    public void SetOpacity(PortalOpacity opacity)
        => Change(portal => portals.SetOpacity(portal, opacity));

    /// <summary>Makes the selected portal a classic mirror, or no mirror when it is one, in a game that has the effect.</summary>
    /// <param name="editor">The editor.</param>
    public static void ToggleClassicMirror(Editor editor)
        => For(editor).ToggleClassicMirror();

    /// <summary>Makes the selected portal a classic mirror, or no mirror when it is one, in a game that has the effect.</summary>
    public void ToggleClassicMirror()
    {
        if (InteractiveChecks.IsSupported(notifications, session.Level.Settings.Engine.Objects.HasPortalMirror, "Classic mirror effect"))
            Change(portals.ToggleClassicMirror);
    }

    private void Change(Action<PortalInstance> change)
    {
        if (selection.Object is PortalInstance portal)
            change(portal);
        else
            notifications.NotifyOrClear("No portal selected.", PopupType.Error);
    }

    // For the callers that still have the editor and not the services of the session.
    private static PortalInteractiveCommands For(Editor editor)
        => editor.Service<PortalInteractiveCommands>();
}
