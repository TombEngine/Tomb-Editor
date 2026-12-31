using TombLib.Extensions;

namespace SoundTool.Extensions;

/// <summary>
/// The menus of SoundTool that open with a right click and can hold commands of extensions (<see cref="ExtensionCommand.ContextMenus"/>). <see cref="ISoundSelection"/> tells what is selected when such
/// a command runs.
/// </summary>
public static class SoundMenus
{
    /// <summary>Gets the menu of the list of sounds.</summary>
    public static ContextMenuPlace Sound { get; } = new("catalog.sound");
}
