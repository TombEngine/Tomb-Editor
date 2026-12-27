using System.Collections.Generic;
using System.Threading;

namespace TombLib.Extensions;

/// <summary>
/// One run of a command of an extension: what the program gives to <see cref="ExtensionCommand.RunAsync"/>. A later version of the library can tell more about the run here, and the commands
/// that exist keep working.
/// </summary>
public sealed class CommandRun
{
    /// <summary>Gets the token that is cancelled when the run should end early. A command that takes long hands it on or looks at it.</summary>
    public CancellationToken CancellationToken { get; init; }

    /// <summary>Gets the values of the run by the names in <see cref="ExtensionCommand.Values"/>. One that is missing has its default.</summary>
    public IReadOnlyDictionary<string, object> Values { get; init; } = new Dictionary<string, object>();

    /// <summary>
    /// Gets or sets what the command answers to an extension that ran it (<see cref="CommandOutcome.Answer"/>), or <see langword="null"/> for nothing. The user does not see it.
    /// </summary>
    public string? Answer { get; set; }

    /// <summary>
    /// Gets a value of the run.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">One of <see cref="ExtensionCommand.Values"/>.</param>
    /// <returns>The value of the run, or the default.</returns>
    public T Get<T>(ExtensionOption<T> value)
        => Values.TryGetValue(value.Name, out object? given) ? (T)given : value.Default;
}
