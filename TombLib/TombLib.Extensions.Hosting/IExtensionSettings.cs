using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Keeps what the user chose about the extensions in the settings of one program. Each program has its own choices, also for an extension that serves several.
/// </summary>
public interface IExtensionSettings
{
    /// <summary>Raised after <see cref="Options"/> has new values, on any thread. It can also be raised when all values are the same.</summary>
    event Action? OptionsChanged;

    /// <summary>Raised after <see cref="HiddenStatusItems"/> has a new value, on any thread. It can also be raised when the value is the same.</summary>
    event Action? HiddenStatusItemsChanged;

    /// <summary>Gets the ids of the extensions that the user turned on.</summary>
    IReadOnlyList<string> TurnedOn { get; }

    /// <summary>Gets the ids of the extensions whose item in the status bar the user has hidden.</summary>
    IReadOnlyList<string> HiddenStatusItems { get; }

    /// <summary>Gets the values of the options of the extensions, as <see cref="ExtensionOptionValues"/> writes them.</summary>
    IReadOnlyDictionary<string, string> Options { get; }

    /// <summary>
    /// Stores whose item in the status bar is hidden.
    /// </summary>
    /// <param name="ids">The ids of the extensions.</param>
    /// <returns>A task that ends when they are stored.</returns>
    Task SetHiddenStatusItemsAsync(IReadOnlyList<string> ids);

    /// <summary>
    /// Stores which extensions are turned on.
    /// </summary>
    /// <param name="ids">The ids.</param>
    /// <returns>A task that ends when they are stored.</returns>
    Task SetTurnedOnAsync(IReadOnlyList<string> ids);

    /// <summary>
    /// Changes <see cref="Options"/>. It is called on the UI thread.
    /// </summary>
    /// <param name="change">Makes the new values from the ones that are stored now. It can run more than once and on any thread.</param>
    /// <returns>A task that ends when <see cref="Options"/> has the new values.</returns>
    /// <exception cref="System.IO.IOException">The settings cannot be written now. The values are as before.</exception>
    /// <exception cref="UnauthorizedAccessException">The settings cannot be written. The values are as before.</exception>
    Task ChangeOptionsAsync(Func<IReadOnlyDictionary<string, string>, IReadOnlyDictionary<string, string>> change);
}
