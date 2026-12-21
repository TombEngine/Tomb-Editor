#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using TombEditor.Selection;
using TombEditor.Sessions;

namespace TombEditor;

// The state that moved out of the editor into the services of the level session. The members here forward to the service of the current session for the callers that still
// reach the state through the editor, and the messages of the services are raised again as the events of EditorEventRaised for the subscribers that listen there. A message
// type is only ever raised from the messenger to the events here, never the other way, so no change comes back as an echo.
public partial class Editor
{
    private ISectorSelectionService? _sectors;

    /// <summary>Gets or sets the selected sectors of the selected room, as <see cref="ISectorSelectionService.Selected"/> of the current level session holds them.</summary>
    public SectorSelection SelectedSectors
    {
        get => Sectors.Selected;
        set => Sectors.Select(value);
    }

    /// <summary>Gets or sets the sectors that the pointer highlights, as <see cref="ISectorSelectionService.Highlighted"/> of the current level session holds them.</summary>
    public SectorSelection HighlightedSectors
    {
        get => Sectors.Highlighted;
        set => Sectors.Highlight(value);
    }

    /// <summary>Gets what the user selected last, sectors or a spatial object (<see cref="ISectorSelectionService.LastKind"/> of the current level session).</summary>
    public LastSelectionType LastSelection => Sectors.LastKind;

    private ISectorSelectionService Sectors
        => _sectors ?? throw new InvalidOperationException("The editor has no level yet.");

    private void RegisterSessionMessages()
    {
        _messenger.Register<Editor, LevelSessionChangedMessage>(this, static (editor, message)
            => editor._sectors = message.Current.Services.GetRequiredService<ISectorSelectionService>());

        _messenger.Register<Editor, SectorSelectionChangedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new SelectedSectorsChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, SectorHighlightChangedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new HighlightedSectorChangedEvent { Previous = message.Previous, Current = message.Current }));

        // A host that already has a session (one that another editor opened for the same level) sends no message for this editor, so the editor takes the service of that
        // session now.
        _sectors = _sessions.Current?.Services.GetRequiredService<ISectorSelectionService>();
    }

#if DEBUG
    // Chains deeper than this are logged: a subscriber of a raised event changed state through a service, whose message came back here, and so on (rule 5 of the bus in
    // docs/editor-state.md). Setters keep their equality check, so a chain ends; a deep one is worth reading.
    private const int DeepBridgeChain = 4;

    private int _bridgeDepth;
#endif

    private void RaiseBridgedEvent(IEditorEvent eventObj)
    {
#if DEBUG
        _bridgeDepth++;

        try
        {
            if (_bridgeDepth > DeepBridgeChain)
                logger.Debug("The message-to-event bridge of the editor is {Depth} events deep at {Event}.", _bridgeDepth, eventObj.GetType().Name);

            RaiseEvent(eventObj);
        }
        finally
        {
            _bridgeDepth--;
        }
#else
        RaiseEvent(eventObj);
#endif
    }
}
