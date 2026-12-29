using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TombLib.Extensions;

/// <summary>
/// Reads the options of the extension, and tells when the user has changed one.
/// Only the program implements it, and a later version can add members.
/// </summary>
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
    /// Raised on the UI thread after the user has changed options of this extension, once for all that changed together. <see cref="Get{T}"/> gives the new values then. The options of other extensions do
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
}

/// <summary>
/// Tells that the user has changed options.
/// </summary>
/// <param name="Names">The names of the options that changed (<see cref="ExtensionOption.Name"/>).</param>
public sealed record OptionsNotice(IReadOnlyList<string> Names);
