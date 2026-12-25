#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace TombEditor.Events;

/// <summary>
/// The subscribers of the legacy events of the editor (<see cref="Editor.EditorEventRaised"/>). Each one is a recipient of its own on the messenger of the editor, which hears the
/// messages of the services and hands them to its handler as the events that they were (<see cref="EditorEventTranslations"/>).
/// </summary>
/// <remarks>
/// <para>
/// So a subscriber has its place among the other recipients of the messenger, by the time at which it subscribed, and keeps that place when it registers for the messages itself
/// instead. The services of a level hear every message before, on the channel of their session.
/// </para>
/// <para>
/// A handler may change state while it hears an event. The message of that change reaches every subscriber at once, before the first message goes on to the next one. Such a chain
/// ends because the setters keep their equality check; a chain deeper than a few events is logged, as it is worth reading.
/// </para>
/// </remarks>
/// <param name="messenger">The messenger of the editor.</param>
/// <param name="thread">The UI thread of the editor, on which the handlers run. It also gives the exception of a handler to the program, so the sender of the message goes on.</param>
internal sealed class EditorEventSubscriptions(IMessenger messenger, SynchronizationContext thread) : IDisposable
{
    private const int DeepChain = 4;

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly SynchronizationContext _thread = thread;
    private readonly List<Subscriber> _subscribers = [];

    // What the message that is delivered now became, which all subscribers share: a change makes one event, not one for each of them.
    private Translation? _current;

    private int _depth;
    private bool _isDisposed;

    /// <summary>Subscribes a handler, after all others. A handler that is added twice hears everything twice. Nothing is heard any more once the editor ended.</summary>
    /// <param name="handler">The handler.</param>
    public void Add(Action<IEditorEvent>? handler)
    {
        if (handler is null || _isDisposed)
            return;

        var subscriber = new Subscriber(this, handler);

        _subscribers.Add(subscriber);

        foreach (IEditorEventTranslation translation in EditorEventTranslations.All)
            translation.Register(messenger, subscriber);
    }

    /// <summary>Takes a handler away, once and the last one when it was added more often. A handler that is not subscribed changes nothing.</summary>
    /// <param name="handler">The handler.</param>
    public void Remove(Action<IEditorEvent>? handler)
    {
        int index = _subscribers.FindLastIndex(subscriber => subscriber.Handler == handler);

        if (index < 0)
            return;

        messenger.UnregisterAll(_subscribers[index]);
        _subscribers.RemoveAt(index);
    }

    /// <summary>Takes every handler away.</summary>
    public void Dispose()
    {
        _isDisposed = true;

        foreach (Subscriber subscriber in _subscribers)
            messenger.UnregisterAll(subscriber);

        _subscribers.Clear();
    }

    // The events of a message: the ones that another subscriber heard already, or new ones for the first subscriber.
    private Translation Translate<TMessage>(TMessage message, Func<TMessage, IEditorEvent[]> translate) where TMessage : class
    {
        if (_current is { } current && ReferenceEquals(current.Message, message))
            return current;

        IEditorEvent[] events = translate(message);

        if (_depth >= DeepChain)
        {
            s_logger.Debug("The events of the editor are {Depth} deep at {Event}: a subscriber of an event changed state that raised another event.",
                _depth + 1, events.FirstOrDefault()?.GetType().Name);
        }

        return new Translation(message, events);
    }

    /// <summary>One subscriber: the recipient of the messages that its handler hears as events.</summary>
    internal sealed class Subscriber
    {
        private readonly EditorEventSubscriptions _owner;
        private readonly SendOrPostCallback _handOver;

        /// <summary>Initializes a new instance of the <see cref="Subscriber"/> class.</summary>
        public Subscriber(EditorEventSubscriptions owner, Action<IEditorEvent> handler)
        {
            _owner = owner;
            Handler = handler;
            _handOver = state => handler((IEditorEvent)state!);
        }

        /// <summary>Gets the handler.</summary>
        public Action<IEditorEvent> Handler { get; }

        /// <summary>Hands a message to the handler, as its events.</summary>
        /// <param name="message">The message.</param>
        /// <param name="translate">Makes the events, for the first subscriber that hears the message.</param>
        /// <param name="handOverAtOnce">Whether the handler runs without the thread of the editor in between, so its exception reaches the sender.</param>
        public void Hear<TMessage>(TMessage message, Func<TMessage, IEditorEvent[]> translate, bool handOverAtOnce) where TMessage : class
        {
            Translation translation = _owner.Translate(message, translate);

            _owner._depth++;

            try
            {
                foreach (IEditorEvent editorEvent in translation.Events)
                {
                    if (handOverAtOnce)
                        Handler(editorEvent);
                    else
                        _owner._thread.Send(_handOver, editorEvent);
                }
            }
            finally
            {
                _owner._depth--;

                // A message that the handler caused took the place in the meantime.
                _owner._current = translation;
            }
        }
    }

    private sealed record Translation(object Message, IEditorEvent[] Events);
}
