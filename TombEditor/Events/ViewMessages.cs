#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Threading;
using TombEditor.Documents;

namespace TombEditor.Events;

/// <summary>
/// Hands the messages of the services to the panels of the main window and to the open windows. A panel hears a message in the place that it has among the other recipients, which is given by the time at which it registered.
/// </summary>
/// <remarks>
/// A handler runs on the UI thread and gives its exception to the program, so the sender of the message goes on with the next recipient. The one message that is different is
/// <see cref="LevelOpenedMessage"/>: its handler runs in the call of the sender, so the exception of a panel that cannot show the level reaches the caller that opens it.
/// </remarks>
/// <param name="messenger">The messenger.</param>
internal sealed class ViewMessages(IMessenger messenger)
{
    private SynchronizationContext? _thread;

    /// <summary>Names the thread on which the handlers run. The start of the program calls it (<see cref="Composition.EditorStart"/>), before there is a view.</summary>
    /// <param name="thread">The UI thread.</param>
    public void RunOn(SynchronizationContext thread)
        => _thread = thread;

    /// <summary>Starts the registration of a panel, which hears every type of message at most once.</summary>
    /// <typeparam name="TView">The type of the panel, or of its view model.</typeparam>
    /// <param name="view">The panel, or its view model. The messenger keeps it until <see cref="Stop"/>.</param>
    /// <returns>What the messages are added to.</returns>
    public Registration<TView> For<TView>(TView view) where TView : class
        => new(this, view);

    /// <summary>Ends all registrations of a panel.</summary>
    /// <param name="view">The panel, or its view model.</param>
    public void Stop(object view)
        => messenger.UnregisterAll(view);

    private void Register<TView, TMessage>(TView view, Action<TView, TMessage> handler) where TView : class where TMessage : class
    {
        SynchronizationContext thread = _thread ?? throw new InvalidOperationException("The UI thread of the views is not known yet.");

        if (typeof(TMessage) == typeof(LevelOpenedMessage))
        {
            messenger.Register<TView, TMessage>(view, (recipient, message) => handler(recipient, message));
            return;
        }

        // One delegate for the registration and not one for each message: a move of the pointer sends messages.
        SendOrPostCallback handOver = message => handler(view, (TMessage)message!);

        messenger.Register<TView, TMessage>(view, (_, message) => thread.Send(handOver, message));
    }

    /// <summary>The registrations of one panel.</summary>
    /// <typeparam name="TView">The type of the panel, or of its view model.</typeparam>
    internal readonly struct Registration<TView> where TView : class
    {
        private readonly ViewMessages _messages;
        private readonly TView _view;

        /// <summary>Initializes a new instance of the <see cref="Registration{TView}"/> struct.</summary>
        /// <param name="messages">The messages.</param>
        /// <param name="view">The panel, or its view model.</param>
        public Registration(ViewMessages messages, TView view)
        {
            _messages = messages;
            _view = view;
        }

        /// <summary>Lets the panel hear a type of message.</summary>
        /// <typeparam name="TMessage">The type of the message.</typeparam>
        /// <param name="handler">The handler, which takes the panel as an argument, so it needs to hold nothing.</param>
        /// <returns>The same registrations, for the next type.</returns>
        public Registration<TView> On<TMessage>(Action<TView, TMessage> handler) where TMessage : class
        {
            _messages.Register(_view, handler);

            return this;
        }
    }
}
