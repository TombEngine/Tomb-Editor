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
        _messenger.Register<Editor, LevelSessionChangedMessage>(this, static (editor, message) => editor._sectors = message.Current.Services.GetRequiredService<ISectorSelectionService>());
        _messenger.Register<Editor, SectorSelectionChangedMessage>(this, static (editor, message) => editor.RaiseEvent(new SelectedSectorsChangedEvent { Previous = message.Previous, Current = message.Current }));
        _messenger.Register<Editor, SectorHighlightChangedMessage>(this, static (editor, message) => editor.RaiseEvent(new HighlightedSectorChangedEvent { Previous = message.Previous, Current = message.Current }));
    }
}
