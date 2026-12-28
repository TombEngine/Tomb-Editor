using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// The menus of WadTool that open with a right click on an object and can hold commands of extensions (<see cref="ExtensionCommand.ContextMenus"/>). <see cref="IWadSelection"/> tells what is
/// selected when such a command runs.
/// </summary>
public static class WadMenus
{
    /// <summary>Gets the menu of a moveable of the destination wad.</summary>
    public static ContextMenuPlace DestinationMoveable { get; } = new("wad.destination.moveable");

    /// <summary>Gets the menu of a static of the destination wad.</summary>
    public static ContextMenuPlace DestinationStatic { get; } = new("wad.destination.static");

    /// <summary>Gets the menu of a sprite sequence of the destination wad.</summary>
    public static ContextMenuPlace DestinationSpriteSequence { get; } = new("wad.destination.spriteSequence");

    /// <summary>Gets the menu of an object of the source wad.</summary>
    public static ContextMenuPlace Source { get; } = new("wad.source");
}
