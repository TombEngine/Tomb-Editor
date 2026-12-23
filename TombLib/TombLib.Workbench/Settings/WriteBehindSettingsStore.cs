using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.Settings;

/// <summary>
/// An <see cref="ISettingsStore"/> that takes a write at once and writes the store behind it in the background: the values read back a new value as soon as the
/// write returns, and the file follows.
/// </summary>
/// <remarks>
/// <para>
/// A program whose commands change a setting and read it back in the same step (a switch of a view, the place of a window as it closes, a value that a drag
/// changes on every move) needs the value in force before the file is written. A write is kept in memory and returns <see cref="SettingsWriteOutcome.Saved"/>
/// at once, which means that the value is in force; one background write at a time hands the values that wait to the inner store together, and the values that
/// arrive while it runs go with the next one.
/// </para>
/// <para>
/// A value that the inner store does not write (the file is refused or cannot be written) stays in force in memory, the failure is logged, and the value goes
/// with the next write or with <see cref="FlushAsync"/>. A reload of the inner store (a hand edit of the file) does not take back a value that is still waiting.
/// </para>
/// </remarks>
public sealed class WriteBehindSettingsStore : ISettingsStore
{
    private readonly ISettingsStore _inner;
    private readonly ILogger _logger;
    private readonly object _gate = new();

    // The values that wait for the inner store, by id; a null value removes the id. The number tells a newer write of the same id apart.
    private readonly Dictionary<string, PendingValue> _pending = new(StringComparer.Ordinal);
    private long _lastNumber;
    private Task<SettingsWriteResult>? _writing;

    /// <summary>
    /// Initializes a new instance of the <see cref="WriteBehindSettingsStore"/> class.
    /// </summary>
    /// <param name="inner">The store that writes the file; load it before the first read.</param>
    /// <param name="logger">The logger of the writes that fail, or <see langword="null"/> for none.</param>
    public WriteBehindSettingsStore(ISettingsStore inner, ILogger? logger = null)
    {
        _inner = inner;
        _logger = logger ?? NullLogger.Instance;
        Values = new OverlaidValues(this);

        _inner.Changed += OnInnerChanged;
    }

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public string FilePath => _inner.FilePath;

    /// <inheritdoc/>
    /// <remarks>The values that wait for the inner store, over the values of the inner store.</remarks>
    public IReadOnlyDictionary<string, JsonElement> Values { get; }

    /// <inheritdoc/>
    public string? RejectionReason => _inner.RejectionReason;

    /// <inheritdoc/>
    public Task LoadAsync(CancellationToken cancellationToken = default)
        => _inner.LoadAsync(cancellationToken);

    /// <inheritdoc/>
    public Task ReloadAsync(CancellationToken cancellationToken = default)
        => _inner.ReloadAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<SettingsWriteResult> SetValueAsync(string id, JsonElement? value, CancellationToken cancellationToken = default)
        => SetValuesAsync([new KeyValuePair<string, JsonElement?>(id, value)], cancellationToken);

    /// <inheritdoc/>
    /// <remarks>Returns a completed task: the values are in force when it returns, and the inner store writes them later.</remarks>
    public Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<KeyValuePair<string, JsonElement?>> values, CancellationToken cancellationToken = default)
    {
        foreach ((string id, _) in values)
            ArgumentException.ThrowIfNullOrWhiteSpace(id);

        if (values.Count == 0)
            return Task.FromResult(new SettingsWriteResult(SettingsWriteOutcome.Saved));

        lock (_gate)
        {
            foreach ((string id, JsonElement? value) in values)
                _pending[id] = new PendingValue(value?.Clone(), ++_lastNumber);

            _writing ??= Task.Run(WriteWaitingAsync, CancellationToken.None);
        }

        return Task.FromResult(new SettingsWriteResult(SettingsWriteOutcome.Saved));
    }

    /// <summary>
    /// Writes every value that waits and returns when the inner store has written it, or has failed to.
    /// </summary>
    /// <returns>How the last write of the inner store ended; <see cref="SettingsWriteOutcome.Saved"/> when nothing waited.</returns>
    public async Task<SettingsWriteResult> FlushAsync()
    {
        Task<SettingsWriteResult> writing;

        lock (_gate)
        {
            if (_pending.Count == 0 && _writing is null)
                return new SettingsWriteResult(SettingsWriteOutcome.Saved);

            writing = _writing ??= Task.Run(WriteWaitingAsync, CancellationToken.None);
        }

        SettingsWriteResult result = await writing.ConfigureAwait(false);

        // A write that started before the last values came in is followed by the one that takes them.
        lock (_gate)
        {
            if (_pending.Count == 0 || !result.Succeeded)
                return result;
        }

        return await FlushAsync().ConfigureAwait(false);
    }

    // Hands the waiting values to the inner store until none waits, or until the inner store fails; the next write or flush tries the failed values again.
    private async Task<SettingsWriteResult> WriteWaitingAsync()
    {
        var result = new SettingsWriteResult(SettingsWriteOutcome.Saved);

        while (true)
        {
            KeyValuePair<string, PendingValue>[] batch;

            lock (_gate)
            {
                if (_pending.Count == 0)
                {
                    _writing = null;

                    return result;
                }

                batch = [.. _pending];
            }

            try
            {
                result = await _inner.SetValuesAsync([.. batch.Select(static pair => new KeyValuePair<string, JsonElement?>(pair.Key, pair.Value.Value))]).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                result = new SettingsWriteResult(SettingsWriteOutcome.Failed, exception.Message);
            }

            lock (_gate)
            {
                if (!result.Succeeded)
                {
                    _writing = null;
                    _logger.LogWarning("The settings file {File} is not written ({Outcome}: {Reason}); the values stay in force until the next write.", FilePath, result.Outcome, result.Reason);

                    return result;
                }

                // A value that changed again while the inner store wrote stays for the next round.
                foreach ((string id, PendingValue written) in batch)
                {
                    if (_pending.TryGetValue(id, out PendingValue current) && current.Number == written.Number)
                        _pending.Remove(id);
                }
            }
        }
    }

    private void OnInnerChanged(object? sender, EventArgs e)
        => Changed?.Invoke(this, EventArgs.Empty);

    private bool TryGetValue(string id, out JsonElement value)
    {
        lock (_gate)
        {
            if (_pending.TryGetValue(id, out PendingValue pending))
            {
                value = pending.Value ?? default;

                return pending.Value is not null;
            }
        }

        return _inner.Values.TryGetValue(id, out value);
    }

    private Dictionary<string, JsonElement> Snapshot()
    {
        KeyValuePair<string, PendingValue>[] waiting;

        // The waiting values are taken first: a value that is written after this is in both, while the other order would miss a value that is written in between and show the old one again.
        lock (_gate)
            waiting = [.. _pending];

        var snapshot = new Dictionary<string, JsonElement>(_inner.Values, StringComparer.Ordinal);

        foreach ((string id, PendingValue pending) in waiting)
        {
            if (pending.Value is { } value)
                snapshot[id] = value;
            else
                snapshot.Remove(id);
        }

        return snapshot;
    }

    private readonly record struct PendingValue(JsonElement? Value, long Number);

    // The values as a reader sees them: a waiting value wins over the inner store, and a waiting removal hides the id.
    private sealed class OverlaidValues(WriteBehindSettingsStore owner) : IReadOnlyDictionary<string, JsonElement>
    {
        public JsonElement this[string key]
            => TryGetValue(key, out JsonElement value) ? value : throw new KeyNotFoundException(key);

        public IEnumerable<string> Keys => owner.Snapshot().Keys;

        public IEnumerable<JsonElement> Values => owner.Snapshot().Values;

        public int Count => owner.Snapshot().Count;

        public bool ContainsKey(string key)
            => owner.TryGetValue(key, out _);

        public bool TryGetValue(string key, [MaybeNullWhen(false)] out JsonElement value)
            => owner.TryGetValue(key, out value);

        public IEnumerator<KeyValuePair<string, JsonElement>> GetEnumerator()
            => owner.Snapshot().GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator()
            => GetEnumerator();
    }
}
