using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Picks;

/// <summary>
/// The picks of one level session, kept as one immutable state that a change replaces, so a reader on another thread always sees values that belong together.
/// </summary>
public sealed class PickService : IPickService, IDisposable
{
    private readonly IMessenger _messenger;
    private readonly Level _level;

    private State _state = State.Initial;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="PickService"/> class with nothing picked, the default palette color and no flyby sequence.
    /// </summary>
    /// <param name="messenger">The messenger of the program, on which the changes are announced.</param>
    /// <param name="session">The level session that the picks belong to.</param>
    public PickService(IMessenger messenger, LevelSession session)
    {
        _messenger = messenger;
        _level = session.Level;
    }

    /// <summary>Gets the palette color of a new level session: a middle gray, which makes a new light white.</summary>
    public static ColorC DefaultPaletteColor { get; } = new(128, 128, 128);

    /// <inheritdoc/>
    public TextureArea Texture => Volatile.Read(ref _state).Texture;

    /// <inheritdoc/>
    public IReadOnlyList<IWadObject> ChosenItems => Volatile.Read(ref _state).ChosenItems;

    /// <inheritdoc/>
    public ObjectInstance? Bookmark
    {
        get
        {
            ObjectInstance? bookmark = Volatile.Read(ref _state).Bookmark;

            return bookmark?.Room is { } room && Array.IndexOf(_level.Rooms, room) != -1 && room.AnyObjects.Contains(bookmark) ? bookmark : null;
        }
    }

    /// <inheritdoc/>
    public ColorC PaletteColor => Volatile.Read(ref _state).PaletteColor;

    /// <inheritdoc/>
    public ushort? FlybySequence => Volatile.Read(ref _state).FlybySequence;

    /// <inheritdoc/>
    public void SelectTexture(TextureArea texture)
    {
        if (_isDisposed)
            return;

        State previous = _state;

        if (texture == previous.Texture)
            return;

        Volatile.Write(ref _state, previous with { Texture = texture });
        _messenger.Send(new SelectedTextureChangedMessage(previous.Texture, texture));
    }

    /// <inheritdoc/>
    public void ChooseItems(IEnumerable<IWadObject>? items)
    {
        if (_isDisposed)
            return;

        State previous = _state;
        IWadObject[] chosen = items?.ToArray() ?? [];

        if (previous.ChosenItems.SequenceEqual(chosen))
            return;

        IReadOnlyList<IWadObject> current = Array.AsReadOnly(chosen);

        Volatile.Write(ref _state, previous with { ChosenItems = current });
        _messenger.Send(new ChosenItemsChangedMessage(previous.ChosenItems, current));
    }

    /// <inheritdoc/>
    public void SetBookmark(ObjectInstance? instance)
    {
        if (_isDisposed)
            return;

        State previous = _state;

        if (ReferenceEquals(instance, previous.Bookmark))
            return;

        Volatile.Write(ref _state, previous with { Bookmark = instance });
        _messenger.Send(new BookmarkChangedMessage(previous.Bookmark, instance));
    }

    /// <inheritdoc/>
    public void UsePaletteColor(ColorC color)
    {
        if (_isDisposed)
            return;

        State previous = _state;

        if (color == previous.PaletteColor)
            return;

        Volatile.Write(ref _state, previous with { PaletteColor = color });
        _messenger.Send(new PaletteColorChangedMessage(previous.PaletteColor, color));
    }

    /// <inheritdoc/>
    public void SelectFlybySequence(ushort? sequence)
    {
        if (_isDisposed)
            return;

        State previous = _state;

        if (sequence == previous.FlybySequence)
            return;

        Volatile.Write(ref _state, previous with { FlybySequence = sequence });
        _messenger.Send(new FlybySequenceChangedMessage(previous.FlybySequence, sequence));
    }

    /// <inheritdoc/>
    public void AnnounceShownTexture(LevelTexture? texture)
    {
        if (!_isDisposed)
            _messenger.Send(new LevelTextureShownMessage(texture));
    }

    /// <inheritdoc/>
    public void Forget(ObjectInstance removed)
    {
        if (ReferenceEquals(removed, _state.Bookmark))
            SetBookmark(null);
    }

    /// <summary>
    /// Ends the service with its level session: from now on it ignores every change and sends nothing.
    /// </summary>
    public void Dispose()
        => _isDisposed = true;

    private sealed record State(TextureArea Texture, IReadOnlyList<IWadObject> ChosenItems, ObjectInstance? Bookmark, ColorC PaletteColor, ushort? FlybySequence)
    {
        public static State Initial { get; } = new(TextureArea.None, Array.Empty<IWadObject>(), null, DefaultPaletteColor, null);
    }
}
