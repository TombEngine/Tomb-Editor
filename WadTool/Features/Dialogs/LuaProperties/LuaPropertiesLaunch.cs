#nullable enable

using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Dialogs;
using WadTool.Notifications;
using WadTool.Sessions;

namespace WadTool.Features.Dialogs.LuaProperties;

/// <summary>Opens the Lua properties of the destination wad as a modal window.</summary>
public static class LuaPropertiesLaunch
{
    /// <summary>Shows the Lua properties window on the destination wad, or tells the user that no destination is loaded.</summary>
    /// <param name="destination">The session of the destination wad, which the window edits, or <see langword="null"/> when none is open.</param>
    /// <param name="notifications">The notifications of the main window.</param>
    /// <param name="owner">The owner of the window.</param>
    /// <param name="focusObjectId">The object that the window starts on, or <see langword="null"/> for the first.</param>
    public static void EditLuaProperties(WadSession? destination, INotificationService notifications, IWindowOwner owner, IWadObjectId? focusObjectId = null)
    {
        if (destination is null)
        {
            notifications.Notify("No destination wad is loaded.", PopupType.Info);
            return;
        }

        // Like every editor of the wad, the window has a session, so nothing else changes the wad under it.
        using EditorSession editor = WadEditorSessions.Of(destination).Open(new WadTarget(destination));

        DialogHost.Show(new LuaPropertiesWindowViewModel(destination, focusObjectId), owner);
    }
}
