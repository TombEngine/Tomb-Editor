using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Threading;

namespace TombEditor.Selection;

/// <summary>
/// The sector selection of one level session, kept as one immutable state that a change replaces, so a reader on another thread always sees a selection, a highlight and a last kind
/// that belong together.
/// </summary>
public sealed class SectorSelectionService : ISectorSelectionService, IDisposable
{
    private readonly IMessenger _messenger;

    private State _state = State.Initial;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SectorSelectionService"/> class with nothing selected.
    /// </summary>
    /// <param name="messenger">The messenger of the editor, on which the changes are announced.</param>
    public SectorSelectionService(IMessenger messenger)
        => _messenger = messenger;

    /// <inheritdoc/>
    public SectorSelection Selected => Volatile.Read(ref _state).Selected;

    /// <inheritdoc/>
    public SectorSelection Highlighted => Volatile.Read(ref _state).Highlighted;

    /// <inheritdoc/>
    public LastSelectionType LastKind => Volatile.Read(ref _state).LastKind;

    /// <inheritdoc/>
    public void Select(SectorSelection selection)
    {
        if (_isDisposed)
            return;

        State previous = _state;
        LastSelectionType lastKind = selection != SectorSelection.None ? LastSelectionType.Sector : previous.LastKind;

        if (selection == previous.Selected && lastKind == previous.LastKind)
            return;

        Volatile.Write(ref _state, previous with { Selected = selection, LastKind = lastKind });

        if (selection != previous.Selected)
            _messenger.Send(new SectorSelectionChangedMessage(previous.Selected, selection));
    }

    /// <inheritdoc/>
    public void Clear()
        => Select(SectorSelection.None);

    /// <inheritdoc/>
    public void Highlight(SectorSelection highlight)
    {
        if (_isDisposed)
            return;

        State previous = _state;

        if (highlight == previous.Highlighted)
            return;

        Volatile.Write(ref _state, previous with { Highlighted = highlight });
        _messenger.Send(new SectorHighlightChangedMessage(previous.Highlighted, highlight));
    }

    /// <inheritdoc/>
    public void NoteObjectSelected()
    {
        if (_isDisposed)
            return;

        Volatile.Write(ref _state, _state with { LastKind = LastSelectionType.SpatialObject });
    }

    /// <summary>
    /// Ends the service with its level session: from now on it ignores every change and sends nothing, so a late caller that still holds it cannot announce a selection of a level
    /// that is gone.
    /// </summary>
    public void Dispose()
        => _isDisposed = true;

    private sealed record State(SectorSelection Selected, SectorSelection Highlighted, LastSelectionType LastKind)
    {
        public static State Initial { get; } = new(SectorSelection.None, SectorSelection.None, LastSelectionType.None);
    }
}
