using System;

namespace TombEditor.Events;

/// <summary>
/// The hub of the legacy events of the editor (<see cref="IEditorEvent"/>): every subscriber hears every event, in the order in which it subscribed, and tells the events apart by
/// type. One hub serves the whole program; the editor raises its events on it and forwards its own event to it.
/// </summary>
/// <remarks>
/// The hub carries the events for the subscribers that still listen to them. New code listens to the messages of the services on the messenger instead, and a service that
/// follows a change does so before the hub delivers the legacy event of that change.
/// </remarks>
public interface IEditorEvents
{
    /// <summary>Occurs when an event is raised; each subscriber hears it in the order in which it subscribed.</summary>
    event Action<IEditorEvent>? Raised;

    /// <summary>Delivers an event to every subscriber now, on the calling thread, which is the UI thread of the editor.</summary>
    /// <param name="editorEvent">The event.</param>
    void Raise(IEditorEvent editorEvent);
}
