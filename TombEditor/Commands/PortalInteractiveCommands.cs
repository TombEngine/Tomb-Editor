#nullable enable

using System;
using TombEditor.Rooms;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>The bodies of the interactive commands that change the selected portal, which the Sectors group claims. Without a selected portal they ask for one.</summary>
internal static class PortalInteractiveCommands
{
    /// <summary>Sets the opacity of the selected portal.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="opacity">The opacity.</param>
    public static void SetOpacity(Editor editor, PortalOpacity opacity)
        => Change(editor, portal => editor.Service<RoomPortals>().SetOpacity(portal, opacity));

    /// <summary>Makes the selected portal a classic mirror, or no mirror when it is one, in a game that has the effect.</summary>
    /// <param name="editor">The editor.</param>
    public static void ToggleClassicMirror(Editor editor)
    {
        if (InteractiveChecks.IsSupported(editor, editor.Level.Settings.Engine.Objects.HasPortalMirror, "Classic mirror effect"))
            Change(editor, editor.Service<RoomPortals>().ToggleClassicMirror);
    }

    private static void Change(Editor editor, Action<PortalInstance> change)
    {
        if (editor.SelectedObject is PortalInstance portal)
            change(portal);
        else
            editor.SendMessage("No portal selected.", PopupType.Error);
    }
}
