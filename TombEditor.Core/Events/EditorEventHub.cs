using NLog;
using System;

namespace TombEditor.Events;

/// <summary>
/// The hub of the legacy events of the editor: a list of subscribers that hear each event at once, in the order in which they subscribed.
/// </summary>
/// <remarks>
/// A subscriber may change state through a service while it hears an event, and the change may raise another event, which every subscriber hears before the first event
/// reaches the next one. Such a chain ends because the setters keep their equality check; a chain deeper than a few events is logged, as it is worth reading.
/// </remarks>
public sealed class EditorEventHub : IEditorEvents
{
    private const int DeepChain = 4;

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private int _depth;

    /// <inheritdoc/>
    public event Action<IEditorEvent>? Raised;

    /// <inheritdoc/>
    public void Raise(IEditorEvent editorEvent)
    {
        _depth++;

        try
        {
            if (_depth > DeepChain)
                s_logger.Debug("The events of the editor are {Depth} deep at {Event}: a subscriber of an event changed state that raised another event.", _depth, editorEvent.GetType().Name);

            Raised?.Invoke(editorEvent);
        }
        finally
        {
            _depth--;
        }
    }
}
