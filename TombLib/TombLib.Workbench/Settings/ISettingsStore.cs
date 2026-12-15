using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.Settings;

/// <summary>
/// One file of setting values: the user file or the project file (plan T43, T46).
/// </summary>
/// <remarks>
/// A store keeps the values as JSON, by flat id, and does not know the descriptors: a value of a module that is not loaded, or of a newer build,
/// stays in the file and is written back untouched.
/// </remarks>
public interface ISettingsStore
{
    /// <summary>
    /// Raised after a reload replaced the values, whatever the file held.
    /// </summary>
    event EventHandler? Changed;

    /// <summary>
    /// Gets the full path of the file.
    /// </summary>
    string FilePath { get; }

    /// <summary>
    /// Gets the values of the file, by flat id.
    /// </summary>
    IReadOnlyDictionary<string, JsonElement> Values { get; }

    /// <summary>
    /// Gets why the file is ignored, or <see langword="null"/> when it was read or is missing. A rejected file is never overwritten.
    /// </summary>
    string? RejectionReason { get; }

    /// <summary>
    /// Reads the file for the first time.
    /// </summary>
    /// <param name="cancellationToken">A token that cancels the read.</param>
    /// <returns>A task that completes when <see cref="Values"/> is current.</returns>
    Task LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the file again, which picks up a hand edit; raises <see cref="Changed"/>.
    /// </summary>
    /// <param name="cancellationToken">A token that cancels the read.</param>
    /// <returns>A task that completes when <see cref="Values"/> is current.</returns>
    Task ReloadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets or removes one value and writes the file.
    /// </summary>
    /// <param name="id">The flat id.</param>
    /// <param name="value">The new value, or <see langword="null"/> to remove the id from the file.</param>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>How the write ended.</returns>
    Task<SettingsWriteResult> SetValueAsync(string id, JsonElement? value, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets or removes several values and writes the file once.
    /// </summary>
    /// <param name="values">The flat ids and their new values; a <see langword="null"/> value removes the id from the file.</param>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>How the write ended; either every value is written or none.</returns>
    Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<KeyValuePair<string, JsonElement?>> values, CancellationToken cancellationToken = default);
}
