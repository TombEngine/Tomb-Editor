using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using WadTool.Sessions;

namespace WadTool.Documents;

/// <summary>
/// The document state of an open wad: whether it has changes that its file does not hold, the file that it belongs to, and the notices of its changes. It is a service of the session of
/// the wad, so a wad that replaces this one starts with a state of its own, without unsaved changes.
/// </summary>
/// <remarks>
/// <para>
/// The owner of a change changes the wad and then tells the state (<see cref="NotifyChanged"/>), which marks the wad unsaved and announces both. A save or a load clears the mark
/// (<see cref="MarkSaved"/>), and a change that the owner reports only as unsaved (the notes, the game version, the animated textures) sets it (<see cref="MarkUnsaved"/>). The state
/// commits each value before it sends its message.
/// </para>
/// <para>
/// The state does not know the role of its wad: a change of the source marks the source unsaved, which nothing reads, since only the destination is saved.
/// </para>
/// </remarks>
public sealed class WadDocumentState
{
    private readonly IMessenger _messenger;

    /// <summary>Initializes a new instance of the <see cref="WadDocumentState"/> class.</summary>
    /// <param name="session">The session of the wad.</param>
    /// <param name="messenger">The messenger of WadTool, on which the changes are announced.</param>
    public WadDocumentState(WadSession session, IMessenger messenger)
    {
        Session = session;
        _messenger = messenger;
    }

    /// <summary>Gets the session of the wad.</summary>
    public WadSession Session { get; }

    /// <summary>Gets a value indicating whether the wad has changes that its file does not hold.</summary>
    public bool HasUnsavedChanges { get; private set; }

    /// <summary>Gets the file that the wad was loaded from or saved to, or <see langword="null"/> for a new or imported wad that has none yet.</summary>
    /// <remarks>The wad holds the name; a save under another name announces it with <see cref="UnsavedChangesMarkedMessage"/>.</remarks>
    public string? FileName
        => string.IsNullOrEmpty(Session.Wad.FileName) ? null : Session.Wad.FileName;

    /// <summary>Gets a value indicating whether saving the wad would keep work that its file does not hold: it has unsaved changes, or no file yet.</summary>
    public bool NeedsSave
        => HasUnsavedChanges || FileName is null;

    /// <summary>Gets the document state of a wad session.</summary>
    /// <param name="session">The session.</param>
    /// <returns>The state, which the session makes at the first call.</returns>
    /// <exception cref="ObjectDisposedException">The session ended.</exception>
    public static WadDocumentState Of(WadSession session)
        => session.Services.GetRequiredService<WadDocumentState>();

    /// <summary>
    /// Reports a change of the content of the wad that the caller made: marks the wad unsaved, then sends <see cref="WadChangedMessage"/> and <see cref="UnsavedChangesMarkedMessage"/>,
    /// in that order.
    /// </summary>
    public void NotifyChanged()
    {
        HasUnsavedChanges = true;

        _messenger.Send(new WadChangedMessage(Session));
        _messenger.Send(new UnsavedChangesMarkedMessage(Session, true));
    }

    /// <summary>Marks the wad as having changes that its file does not hold, and sends <see cref="UnsavedChangesMarkedMessage"/>.</summary>
    public void MarkUnsaved()
        => Mark(true);

    /// <summary>Marks the wad as matching its file, after a save or a load, and sends <see cref="UnsavedChangesMarkedMessage"/>.</summary>
    public void MarkSaved()
        => Mark(false);

    /// <summary>Marks the wad as matching its file, as <see cref="MarkSaved"/> does, and sends <see cref="WadSavedMessage"/>: the wad was written to its file.</summary>
    public void NotifySaved()
    {
        Mark(false);

        _messenger.Send(new WadSavedMessage(Session));
    }

    private void Mark(bool unsaved)
    {
        HasUnsavedChanges = unsaved;

        _messenger.Send(new UnsavedChangesMarkedMessage(Session, unsaved));
    }
}
