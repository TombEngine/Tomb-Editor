using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.Settings;

/// <summary>
/// An <see cref="ISettingsStore"/> that keeps its values in memory and has no file: settings that last as long as the program that made them, such as the ones of
/// a tool that renders views for a picture, or of a test.
/// </summary>
/// <remarks>
/// A write completes before it returns, so a change is in force, and its notices are raised, by the time the call returns.
/// </remarks>
public sealed class MemorySettingsStore : ISettingsStore
{
    private readonly object _gate = new();
    private Dictionary<string, JsonElement> _values = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    /// <remarks>Never raised: nothing outside the store changes its values.</remarks>
    public event EventHandler? Changed
    {
        add { }
        remove { }
    }

    /// <inheritdoc/>
    /// <remarks>Empty: the store has no file.</remarks>
    public string FilePath => string.Empty;

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, JsonElement> Values
    {
        get
        {
            lock (_gate)
                return _values;
        }
    }

    /// <inheritdoc/>
    public string? RejectionReason => null;

    /// <inheritdoc/>
    public Task LoadAsync(CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    /// <inheritdoc/>
    public Task ReloadAsync(CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    /// <inheritdoc/>
    public Task<SettingsWriteResult> SetValueAsync(string id, JsonElement? value, CancellationToken cancellationToken = default)
        => SetValuesAsync([new KeyValuePair<string, JsonElement?>(id, value)], cancellationToken);

    /// <inheritdoc/>
    public Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<KeyValuePair<string, JsonElement?>> values, CancellationToken cancellationToken = default)
    {
        foreach ((string id, _) in values)
            ArgumentException.ThrowIfNullOrWhiteSpace(id);

        lock (_gate)
        {
            // A reader keeps the dictionary that it was given, so a write replaces it instead of changing it.
            var next = new Dictionary<string, JsonElement>(_values, StringComparer.Ordinal);

            foreach ((string id, JsonElement? value) in values)
            {
                if (value is { } element)
                    next[id] = element.Clone();
                else
                    next.Remove(id);
            }

            _values = next;
        }

        return Task.FromResult(new SettingsWriteResult(SettingsWriteOutcome.Saved));
    }
}
