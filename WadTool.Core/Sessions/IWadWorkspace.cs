using TombLib.Wad;

namespace WadTool.Sessions;

/// <summary>
/// The open wads of WadTool by role: one session in the destination role, which the user edits, and one in the source role, which objects are copied from. Each role holds at most one
/// session; opening a wad in a role ends the session that had it and leaves the other role as it was. The workspace also holds the main selection, which names a role and an object, so
/// it spans both wads.
/// </summary>
/// <remarks>
/// Code that lives as long as the program reads the session of a role when it starts its work, or again on <see cref="WadSessionChangedMessage"/>, and keeps no reference to a session or
/// its services beyond that. The workspace is used on the UI thread, where the commands and the views run.
/// </remarks>
public interface IWadWorkspace
{
    /// <summary>Gets the session of the destination role, or <see langword="null"/> when no destination wad is open.</summary>
    WadSession? Destination { get; }

    /// <summary>Gets the session of the source role, or <see langword="null"/> when no source wad is open.</summary>
    WadSession? Source { get; }

    /// <summary>
    /// Gets or sets the object that the user selected in one of the two trees, or <see langword="null"/> for none. Setting another value sends <see cref="MainSelectionChangedMessage"/>.
    /// </summary>
    MainSelection? MainSelection { get; set; }

    /// <summary>Gets the session of a role.</summary>
    /// <param name="area">The role.</param>
    /// <returns>The session, or <see langword="null"/> when no wad is open in the role.</returns>
    WadSession? Get(WadArea area);

    /// <summary>
    /// Opens a session for a wad in a role: the new session is made first, then it takes the role, then the main selection is repaired (a selection in the role stays when the new wad
    /// holds its object and is cleared otherwise), then <see cref="WadSessionChangedMessage"/> is sent, followed by <see cref="MainSelectionChangedMessage"/> when the selection was
    /// cleared, and then the session that had the role ends.
    /// </summary>
    /// <param name="area">The role.</param>
    /// <param name="wad">The wad, loaded and checked by the caller.</param>
    /// <returns>The new session.</returns>
    WadSession Open(WadArea area, Wad2 wad);

    /// <summary>
    /// Leaves a role empty, in the order of <see cref="Open"/>: the role is emptied, a selection in it is cleared, the messages are sent, and the session that had the role ends. A role that
    /// is empty already stays as it is and nothing is sent.
    /// </summary>
    /// <param name="area">The role.</param>
    void Close(WadArea area);
}
