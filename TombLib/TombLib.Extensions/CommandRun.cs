using System;
using System.Collections.Generic;
using System.Threading;

namespace TombLib.Extensions;

/// <summary>
/// One run of a command of an extension: what the program gives to <see cref="ExtensionCommand.RunAsync"/>. A later version of the library can tell more about the run here, and the commands
/// that exist keep working.
/// </summary>
public sealed class CommandRun
{
    /// <summary>Gets the token that is cancelled when the run should end early, also when the program ends. A command that takes long hands it on or looks at it.</summary>
    public CancellationToken CancellationToken { get; init; }

    /// <summary>
    /// Gets what a command that takes long tells how far it is, on any thread. The first report opens a small window beside the main window, whose button cancels
    /// <see cref="CancellationToken"/>, and the end of the run closes it. A command that works on the UI thread without a break cannot be seen in it.
    /// </summary>
    public IProgress<CommandProgress> Progress { get; init; } = new NoProgress();

    /// <summary>Gets the values of the run by the names in <see cref="ExtensionCommand.Values"/>. One that is missing has its default.</summary>
    public IReadOnlyDictionary<string, object> Values { get; init; } = new Dictionary<string, object>();

    /// <summary>
    /// Gets the modifier keys that the user held when a click in the menu or on a button started the command, for example to work the other way around with Shift. There are none when a key started it,
    /// because they belong to the shortcut then, or when an extension did.
    /// </summary>
    public HeldKeys HeldKeys { get; init; }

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

    private sealed class NoProgress : IProgress<CommandProgress>
    {
        public void Report(CommandProgress value)
        { }
    }
}
