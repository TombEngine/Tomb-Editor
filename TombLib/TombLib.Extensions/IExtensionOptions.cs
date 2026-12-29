using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TombLib.Extensions;

/// <summary>
/// Reads and sets the options of the extension, and tells when one has changed.
/// Only the program implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// Each program keeps its own values. An extension that wants one of them to be the same in several programs keeps it in a file of its own in <see cref="IExtensionFiles.DataFolder"/>, which is the same folder in every
/// program: it writes the file when <see cref="Changed"/> comes and <see cref="OptionsNotice.IsOwn"/> is not set, watches it with a <see cref="System.IO.FileSystemWatcher"/>, and sets the option when the file changes.
/// </remarks>
/// <example>
/// A backup that runs in an interval which the user can change at any time:
/// <code>
/// private readonly System.Timers.Timer _timer = new();
///
/// options.Changed += _ =&gt; SetIntervalAsync();
/// program.Ready += _ =&gt; { _timer.Start(); return SetIntervalAsync(); };
///
/// private Task SetIntervalAsync()
/// {
///     _timer.Interval = TimeSpan.FromMinutes(options.Get(s_minutes)).TotalMilliseconds;
///
///     return Task.CompletedTask;
/// }
/// </code>
/// </example>
public interface IExtensionOptions
{
    /// <summary>
    /// Raised on the UI thread after options of this extension have changed, by the user or by the extension itself (<see cref="OptionsNotice.IsOwn"/>), once for all that changed together. <see cref="Get{T}"/> gives the new values then. The options of other extensions do
    /// not raise it.
    /// </summary>
    event Func<OptionsNotice, Task> Changed;

    /// <summary>
    /// Gets the value of an option. Ask each time that the value is used, because the user can change it.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="option">The option, which the extension has registered.</param>
    /// <returns>The value of the user, or the default.</returns>
    T Get<T>(ExtensionOption<T> option);

    /// <summary>
    /// Sets the value of an option. The program saves it as if the user had set it.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="option">The option, which the extension has registered.</param>
    /// <param name="value">The value.</param>
    /// <returns>What <see cref="SetAsync(IReadOnlyList{OptionValue})"/> gives.</returns>
    /// <exception cref="ArgumentException">The option cannot have the value.</exception>
    Task<OptionsOutcome> SetAsync<T>(ExtensionOption<T> option, T value);

    /// <summary>
    /// Sets the values of several options together, so <see cref="Changed"/> comes once. It can be called on any thread.
    /// </summary>
    /// <param name="values">The options with their values.</param>
    /// <returns>
    /// <see cref="OutcomeKind.Done"/> when the new values count, <see cref="OutcomeKind.Unchanged"/> when the options have the values already, or <see cref="OutcomeKind.Refused"/> when the program did not take them. Then none is set.
    /// </returns>
    /// <remarks>
    /// A program can write its settings later than this ends. When it cannot write them, its log says so, and the values count only until the program ends, as every other setting that the user changes meanwhile.
    /// The page of the options shows the new values when it is open. A value that the user has changed there and not applied stays, and counts when the user applies it.
    /// </remarks>
    /// <exception cref="ArgumentException">An option cannot have its value. None is set.</exception>
    Task<OptionsOutcome> SetAsync(IReadOnlyList<OptionValue> values);
}

/// <summary>
/// Tells that options have changed.
/// </summary>
/// <param name="Names">The names of the options that changed (<see cref="ExtensionOption.Name"/>).</param>
public sealed record OptionsNotice(IReadOnlyList<string> Names)
{
    /// <summary>Gets a value indicating whether the extension has set all of them itself (<see cref="IExtensionOptions.SetAsync(IReadOnlyList{OptionValue})"/>).</summary>
    public bool IsOwn { get; init; }
}

/// <summary>
/// What became of options that an extension has set.
/// </summary>
/// <param name="Kind">How it ended.</param>
public sealed record OptionsOutcome(OutcomeKind Kind) : Outcome(Kind);
