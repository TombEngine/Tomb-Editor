using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.Settings;

/// <summary>
/// An <see cref="ISettings"/> that remembers the values that <see cref="Get{T}"/> read, so a hot path (a frame of a 3D view, a pass over every object) reads a
/// setting without reading it from the store again; a change of any setting forgets them all.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="ISettings.Get{T}"/> of the settings service reads the stored text on every call. This decorator keeps the value that a read gave until the next change
/// notice of the inner settings, and passes every other member through. It forgets every value at the first notice of a change, before the handlers that come after
/// it run, so a handler of that change reads the new values of every setting that changed with it.
/// </para>
/// <para>
/// A value is shared between the callers that read it until the next change: a caller does not change a list or an object that it was given.
/// </para>
/// </remarks>
public sealed class CachedSettings : ISettings, IDisposable
{
    private readonly ISettings _inner;
    private readonly ConcurrentDictionary<string, object?> _values = new(StringComparer.Ordinal);
    private long _generation;

    /// <summary>
    /// Initializes a new instance of the <see cref="CachedSettings"/> class.
    /// </summary>
    /// <param name="inner">The settings; make the decorator before anything else subscribes to their changes, so it forgets the values first.</param>
    public CachedSettings(ISettings inner)
    {
        _inner = inner;
        _inner.SettingChanged += OnSettingChanged;
    }

    /// <inheritdoc/>
    public event EventHandler<SettingChangedEventArgs>? SettingChanged
    {
        add => _inner.SettingChanged += value;
        remove => _inner.SettingChanged -= value;
    }

    /// <inheritdoc/>
    public bool HasProjectScope => _inner.HasProjectScope;

    /// <inheritdoc/>
    /// <remarks>The value that the last read gave, until a setting changes.</remarks>
    public T Get<T>(SettingDescriptor<T> descriptor)
    {
        if (_values.TryGetValue(descriptor.Id, out object? remembered) && remembered is T value)
            return value;

        // A change that comes in during the read leaves the value it gave unremembered, so it is read again next time.
        long generation = Interlocked.Read(ref _generation);
        T read = _inner.Get(descriptor);

        if (Interlocked.Read(ref _generation) == generation)
            _values[descriptor.Id] = read;

        return read;
    }

    /// <inheritdoc/>
    public object? GetValue(SettingDescriptor descriptor)
        => _inner.GetValue(descriptor);

    /// <inheritdoc/>
    public object? GetStoredValue(SettingDescriptor descriptor, SettingScopes scope)
        => _inner.GetStoredValue(descriptor, scope);

    /// <inheritdoc/>
    public bool IsSet(SettingDescriptor descriptor, SettingScopes scope)
        => _inner.IsSet(descriptor, scope);

    /// <inheritdoc/>
    public Task<SettingsWriteResult> SetValueAsync(SettingDescriptor descriptor, object? value, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default)
        => _inner.SetValueAsync(descriptor, value, scope, cancellationToken);

    /// <inheritdoc/>
    public Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<SettingValue> values, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default)
        => _inner.SetValuesAsync(values, scope, cancellationToken);

    /// <inheritdoc/>
    public Task<SettingsWriteResult> SetAsync<T>(SettingDescriptor<T> descriptor, T value, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default)
        => _inner.SetAsync(descriptor, value, scope, cancellationToken);

    /// <inheritdoc/>
    public Task<SettingsWriteResult> ResetAsync(SettingDescriptor descriptor, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default)
        => _inner.ResetAsync(descriptor, scope, cancellationToken);

    /// <inheritdoc/>
    public Task<SettingsWriteResult> ResetValuesAsync(IReadOnlyList<SettingDescriptor> descriptors, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default)
        => _inner.ResetValuesAsync(descriptors, scope, cancellationToken);

    /// <inheritdoc/>
    public Task ReloadAsync(CancellationToken cancellationToken = default)
        => _inner.ReloadAsync(cancellationToken);

    /// <inheritdoc/>
    public IDisposable Subscribe<T>(SettingDescriptor<T> descriptor, Action<T> handler)
        => _inner.Subscribe(descriptor, handler);

    /// <summary>
    /// Stops listening to the changes of the inner settings.
    /// </summary>
    public void Dispose()
        => _inner.SettingChanged -= OnSettingChanged;

    private void OnSettingChanged(object? sender, SettingChangedEventArgs e)
    {
        Interlocked.Increment(ref _generation);
        _values.Clear();
    }
}
