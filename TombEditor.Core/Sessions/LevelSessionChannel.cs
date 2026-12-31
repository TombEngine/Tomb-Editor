using CommunityToolkit.Mvvm.Messaging;
using System;

namespace TombEditor.Sessions;

/// <summary>
/// The channel of a level session on the messenger of the program, whose token is the id of the session (<see cref="LevelSession.Id"/>). A change of the level of a session is
/// sent on that channel first, where the services of the session that follow the level hear it (its statistics, the watcher of its files), and then to every recipient that
/// registered without a channel, the views among them. So the state of the session has followed a change before any view hears of it, whatever order the messenger delivers
/// the recipients of one send in, and the services of another session never hear it.
/// </summary>
/// <remarks>
/// A service of a session registers on this channel only, also for a message that is not a change of the level (the applied settings, a compile). The messenger gives the place of a
/// recipient that unregistered to the next one that registers, so a service that registered without a channel would leave its place, before the views, to whatever tool window
/// opens after the next level, and that window would hear a change before the views do.
/// </remarks>
public static class LevelSessionChannel
{
    /// <summary>
    /// Registers a service of a level session for a change of the level of that session, on the channel of the session.
    /// </summary>
    /// <typeparam name="TRecipient">The type of the service.</typeparam>
    /// <typeparam name="TMessage">The type of the message of the change; only that exact type is delivered.</typeparam>
    /// <param name="messenger">The messenger of the program.</param>
    /// <param name="recipient">The service. <see cref="IMessenger.UnregisterAll(object)"/> ends its registrations on every channel.</param>
    /// <param name="session">The level session of the service.</param>
    /// <param name="handler">What the service does with the change.</param>
    public static void RegisterInSession<TRecipient, TMessage>(this IMessenger messenger, TRecipient recipient, LevelSession session, MessageHandler<TRecipient, TMessage> handler)
        where TRecipient : class
        where TMessage : class
        => messenger.Register<TRecipient, TMessage, Guid>(recipient, session.Id, handler);

    /// <summary>
    /// Sends a message that the services of a session follow: on the channel of the session first, then to every recipient that registered without a channel.
    /// </summary>
    /// <typeparam name="TMessage">The type of the message, which selects its recipients.</typeparam>
    /// <param name="messenger">The messenger of the program.</param>
    /// <param name="message">The message.</param>
    /// <param name="session">The level session, or <see langword="null"/> before the first level, when no service hears the message.</param>
    public static void SendThroughSession<TMessage>(this IMessenger messenger, TMessage message, LevelSession? session)
        where TMessage : class
    {
        if (session is not null)
            messenger.Send(message, session.Id);

        messenger.Send(message);
    }
}
