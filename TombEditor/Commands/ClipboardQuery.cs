#nullable enable

namespace TombEditor.Commands;

/// <summary>
/// Tells what the clipboard holds, so that the rules of the menus do not read the clipboard of the user in a test.
/// </summary>
public interface IClipboardQuery
{
    /// <summary>Tells whether the clipboard holds something that the editor can paste.</summary>
    /// <param name="roomMode"><see langword="true"/> to ask for rooms (the 2D map), <see langword="false"/> for objects.</param>
    /// <param name="includeSectors"><see langword="true"/> when copied sectors count as well, which they do in the main menu.</param>
    /// <returns><see langword="true"/> when the editor can paste the clipboard; a busy clipboard counts as empty.</returns>
    bool CanPaste(bool roomMode, bool includeSectors);

    /// <summary>Tells whether the clipboard holds copied sectors, whose textures can be pasted on their own.</summary>
    /// <returns><see langword="true"/> when it does; a busy clipboard counts as empty.</returns>
    bool HoldsSectors();
}

/// <summary>
/// The clipboard of the system (<see cref="ClipboardHelper"/>).
/// </summary>
public sealed class ClipboardQuery : IClipboardQuery
{
    /// <inheritdoc />
    public bool CanPaste(bool roomMode, bool includeSectors)
        => ClipboardHelper.CanPaste(roomMode, includeSectors);

    /// <inheritdoc />
    public bool HoldsSectors()
        => ClipboardHelper.HoldsSectors();
}
