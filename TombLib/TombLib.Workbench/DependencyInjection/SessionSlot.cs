using System;

namespace TombLib.Workbench.DependencyInjection;

/// <summary>
/// Holds the session of one service scope, so that the services of the scope can take their session by constructor. <see cref="SessionScopeExtensions.CreateSession{TSession}"/> fills it
/// as soon as the session is made, before the session is handed to anyone who could resolve its services.
/// </summary>
/// <typeparam name="TSession">The type of the session: what one open document, level or wad is to the application.</typeparam>
/// <remarks>
/// One container makes the scopes of every kind of session, and the container cannot tell them apart. The slot of a scope that was made for another kind of session, or for
/// none, stays empty, so a service that takes a session of this kind fails there instead of starting a second, empty copy of the state.
/// </remarks>
public sealed class SessionSlot<TSession> where TSession : class
{
    /// <summary>Gets the session of the scope, or <see langword="null"/> when the scope belongs to no session of this kind.</summary>
    public TSession? Session { get; private set; }

    /// <summary>Gives the scope its session.</summary>
    /// <param name="session">The session that the scope was made for.</param>
    /// <exception cref="InvalidOperationException">The scope already has a session: a scope belongs to one session for its whole life.</exception>
    internal void Fill(TSession session)
    {
        if (Session is not null)
            throw new InvalidOperationException($"The scope already belongs to a session of the type {typeof(TSession).Name}.");

        Session = session;
    }
}
