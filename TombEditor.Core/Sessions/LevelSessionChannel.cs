using CommunityToolkit.Mvvm.Messaging;
using System;

namespace TombEditor.Sessions;

/// <summary>
/// The channel of a level session on the messenger of the editor, whose token is the id of the session (<see cref="LevelSession.Id"/>). A change of the level of a session is
/// sent on that channel first, where the services of the session that follow the level hear it (its statistics, the watcher of its files), and then to every recipient that
/// registered without a channel, the views among them. So the state of the session has followed a change before any view hears of it, whatever order the messenger delivers
/// the recipients of one send in, and the services of another session never hear it.
/// </summary>
public static class LevelSessionChannel
{
    /// <summary>
    /// Registers a service of a level session for a change of the level of that session, on the channel of the session.
    /// </summary>
    /// <typeparam name="TRecipient">The type of the service.</typeparam>
    /// <typeparam name="TMessage">The type of the message of the change; only that exact type is delivered.</typeparam>
    /// <param name="messenger">The messenger of the editor.</param>
    /// <param name="recipient">The service. <see cref="IMessenger.UnregisterAll(object)"/> ends its registrations on every channel.</param>
    /// <param name="session">The level session of the service.</param>
    /// <param name="handler">What the service does with the change.</param>
    public static void RegisterInSession<TRecipient, TMessage>(this IMessenger messenger, TRecipient recipient, LevelSession session, MessageHandler<TRecipient, TMessage> handler)
        where TRecipient : class
        where TMessage : class
        => messenger.Register<TRecipient, TMessage, Guid>(recipient, session.Id, handler);

    /// <summary>
    /// Sends a change of the level of a session: on the channel of the session first, then to every recipient that registered without a channel.
    /// </summary>
    /// <typeparam name="TMessage">The type of the message, which selects its recipients.</typeparam>
    /// <param name="messenger">The messenger of the editor.</param>
    /// <param name="message">The message of the change.</param>
    /// <param name="session">The level session whose level changed.</param>
    internal static void SendThroughSession<TMessage>(this IMessenger messenger, TMessage message, LevelSession session)
        where TMessage : class
    {
        messenger.Send(message, session.Id);
        messenger.Send(message);
    }
}
