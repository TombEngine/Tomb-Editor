#nullable enable

using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Dialogs;
using WadTool.Notifications;

namespace WadTool.Features.Dialogs.LuaProperties;

/// <summary>Opens the Lua properties of the destination wad as a modal window.</summary>
public static class LuaPropertiesLaunch
{
    /// <summary>Shows the Lua properties window on the destination wad, or tells the user that no destination is loaded.</summary>
    /// <param name="tool">The tool object, whose destination the window edits.</param>
    /// <param name="notifications">The notifications of the main window.</param>
    /// <param name="owner">The owner of the window.</param>
    /// <param name="focusObjectId">The object that the window starts on, or <see langword="null"/> for the first.</param>
    public static void EditLuaProperties(WadToolClass tool, INotificationService notifications, IWindowOwner owner, IWadObjectId? focusObjectId = null)
    {
        if (tool.DestinationWad is null)
        {
            notifications.Notify("No destination wad is loaded.", PopupType.Info);
            return;
        }

        var luaViewModel = new LuaPropertiesWindowViewModel(tool, tool.DestinationWad, focusObjectId);
        DialogHost.Show(luaViewModel, owner);
    }
}
