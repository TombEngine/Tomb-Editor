using Microsoft.Extensions.DependencyInjection;
using System;

namespace TombEditor.Sessions;

/// <summary>
/// Asks the session that is open now for a service (<see cref="ICurrent{T}"/>).
/// </summary>
/// <typeparam name="T">The service of the session.</typeparam>
/// <param name="sessions">Holds the session that is open now.</param>
internal sealed class CurrentSessionService<T>(ILevelSessionHost sessions) : ICurrent<T> where T : class
{
    /// <inheritdoc/>
    public T Value
        => (sessions.Current ?? throw new InvalidOperationException($"No level is open yet, so there is no {typeof(T).Name}.")).Services.GetRequiredService<T>();
}
