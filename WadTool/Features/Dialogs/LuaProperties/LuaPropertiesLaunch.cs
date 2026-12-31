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
    /// <summary>Shows the Lua properties window on the destination wad.</summary>
    /// <param name="destination">The session of the destination wad, which the window edits.</param>
    /// <param name="owner">The owner of the window.</param>
    /// <param name="focusObjectId">The object that the window starts on, or <see langword="null"/> for the first.</param>
    /// <returns>Whether the user accepted the window.</returns>
    public static bool EditLuaProperties(WadSession destination, IWindowOwner owner, IWadObjectId? focusObjectId = null)
    {
        // Like every editor of the wad, the window has a session, so nothing else changes the wad under it.
        using EditorSession editor = WadEditorSessions.Of(destination).Open(new WadTarget(destination));

        return DialogHost.Show(new LuaPropertiesWindowViewModel(destination, focusObjectId), owner);
    }
}
