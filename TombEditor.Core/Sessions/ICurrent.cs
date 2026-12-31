using System;

namespace TombEditor.Sessions;

/// <summary>
/// A handle on a service of the level session that is open now, for code that lives as long as the program: it takes one handle per service that it uses, so its constructor names what it
/// uses. A service of a session takes the other services of the session directly.
/// </summary>
/// <typeparam name="T">The service of the session.</typeparam>
public interface ICurrent<out T> where T : class
{
    /// <summary>
    /// Gets the service of the session that is open now. Read it again for each piece of work and do not keep it: the service ends when another level is opened.
    /// </summary>
    /// <exception cref="InvalidOperationException">No level is open yet.</exception>
    T Value { get; }
}
