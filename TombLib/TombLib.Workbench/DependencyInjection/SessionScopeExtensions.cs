using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace TombLib.Workbench.DependencyInjection;

/// <summary>
/// The plumbing of a session that lives in a service scope: one scope per session, made by the host of the sessions and disposed when the session ends, with the session itself
/// resolvable from its scope, so the services of the session take it by constructor.
/// </summary>
/// <remarks>
/// Each application keeps its own session types and its own host, which decides when a session begins and ends; this is the part that every such host does the same way.
/// </remarks>
public static class SessionScopeExtensions
{
    /// <summary>
    /// Registers the slot of a session type and the session itself, both scoped: resolving the session from a scope that was not made for one of its kind throws, and resolving it from
    /// the root throws when scope validation is on.
    /// </summary>
    /// <typeparam name="TSession">The type of the session.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>Both registrations use TryAdd, so registering the same session type twice registers it once.</remarks>
    public static IServiceCollection AddSessionSlot<TSession>(this IServiceCollection services) where TSession : class
    {
        services.TryAddScoped<SessionSlot<TSession>>();
        services.TryAddScoped(static provider => provider.GetRequiredService<SessionSlot<TSession>>().Session
            ?? throw new InvalidOperationException($"The scope belongs to no session of the type {typeof(TSession).Name}: the services of a session are resolved from the scope that was made for it."));

        return services;
    }

    /// <summary>
    /// Makes the scope of a new session, makes the session over it and then gives the scope its session.
    /// </summary>
    /// <typeparam name="TSession">The type of the session, registered with <see cref="AddSessionSlot{TSession}"/>.</typeparam>
    /// <param name="scopes">Makes the scope.</param>
    /// <param name="create">
    /// Makes the session over its scope; the session owns the scope and disposes it when it ends. The slot is filled after it returns, so it resolves no service that takes the
    /// session: such a service throws there.
    /// </param>
    /// <returns>The session.</returns>
    /// <remarks>When <paramref name="create"/> throws, the scope is disposed and the exception comes out.</remarks>
    public static TSession CreateSession<TSession>(this IServiceScopeFactory scopes, Func<IServiceScope, TSession> create) where TSession : class
    {
        IServiceScope scope = scopes.CreateScope();

        try
        {
            TSession session = create(scope);

            scope.ServiceProvider.GetRequiredService<SessionSlot<TSession>>().Fill(session);

            return session;
        }
        catch
        {
            scope.Dispose();

            throw;
        }
    }
}
