using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.Settings;

/// <summary>
/// The default <see cref="ISettings"/>: the effective values over a user store and an optional project store (plan T43).
/// </summary>
/// <remarks>
/// The service reads the stores and the descriptors only through their interfaces, so a test needs no file. It detects changes by comparing the effective
/// value of each known setting before and after a write or a reload, which is why one reload raises one event per changed id and a reload that changes
/// nothing raises none. A setting is known when the registry holds it or when the program asked for it.
/// </remarks>
public sealed class SettingsService : ISettings, IDisposable
{
    private static readonly JsonSerializerOptions s_valueOptions = new()
    {
        Converters = { new JsonStringEnumConverter() },
        PropertyNameCaseInsensitive = true
    };

    private readonly ISettingsRegistry _registry;
    private readonly ISettingsStore _userStore;
    private readonly ISettingsStore? _projectStore;
    private readonly ILogger _logger;
    private readonly Action<Action>? _post;

    private readonly object _gate = new();
    private readonly Dictionary<string, SettingDescriptor> _known = new(StringComparer.Ordinal);
    private readonly Dictionary<string, object?> _snapshot = new(StringComparer.Ordinal);
    private readonly HashSet<string> _warned = new(StringComparer.Ordinal);
    private readonly List<Action<string>> _subscriptions = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsService"/> class.
    /// </summary>
    /// <param name="registry">The declarations of the settings.</param>
    /// <param name="userStore">The user file; load it before the service is used.</param>
    /// <param name="projectStore">The project file, or <see langword="null"/> when there is no project (then only the user scope exists); load it too.</param>
    /// <param name="logger">The logger, or <see langword="null"/> for none.</param>
    /// <param name="post">
    /// Runs a notification on the thread the application wants its handlers on (the UI thread), or <see langword="null"/> to notify on the thread that
    /// made the change. A write and a reload can complete on a pool thread; with <paramref name="post"/> the handlers of <see cref="SettingChanged"/> and of
    /// <see cref="Subscribe{T}"/> run where the application says, once at the source, so no subscriber marshals by hand.
    /// </param>
    public SettingsService(ISettingsRegistry registry, ISettingsStore userStore, ISettingsStore? projectStore = null, ILogger? logger = null, Action<Action>? post = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(userStore);

        _registry = registry;
        _userStore = userStore;
        _projectStore = projectStore;
        _logger = logger ?? NullLogger.Instance;
        _post = post;

        _registry.Changed += OnRegistryChanged;
        _userStore.Changed += OnStoreChanged;

        if (_projectStore is not null)
            _projectStore.Changed += OnStoreChanged;

        foreach (SettingDescriptor descriptor in _registry.Descriptors)
            Track(descriptor);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The handlers run on the thread of the <c>post</c> hook of the constructor, or on the thread that made the change when there is none.
    /// </remarks>
    public event EventHandler<SettingChangedEventArgs>? SettingChanged;

    /// <inheritdoc/>
    public T Get<T>(SettingDescriptor<T> descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        Track(descriptor);

        // The value is null only for a reference type whose default is null, which the descriptor then returns itself.
        return Resolve(descriptor) is T value ? value : descriptor.Default;
    }

    /// <inheritdoc/>
    public bool HasProjectScope => _projectStore is not null;

    public object? GetValue(SettingDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        Track(descriptor);

        return Resolve(descriptor);
    }

    public object? GetStoredValue(SettingDescriptor descriptor, SettingScopes scope)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        ISettingsStore? store = GetStore(scope);

        return store is not null && descriptor.Scopes.HasFlag(scope) && TryRead(descriptor, store, out object? value) ? value : null;
    }

    public Task<SettingsWriteResult> SetValueAsync(SettingDescriptor descriptor, object? value, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        if (descriptor.ValidateValue(value) is { } reason)
            return Task.FromResult(new SettingsWriteResult(SettingsWriteOutcome.Invalid, reason));

        JsonElement element;

        try
        {
            element = JsonSerializer.SerializeToElement(value, descriptor.ValueType, s_valueOptions);
        }
        catch (Exception exception) when (exception is NotSupportedException or JsonException)
        {
            return Task.FromResult(new SettingsWriteResult(SettingsWriteOutcome.Invalid, exception.Message));
        }

        return WriteAsync(descriptor, scope, element, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<SettingValue> values, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default)
    {
        if (scope is not (SettingScopes.User or SettingScopes.Project))
            return new SettingsWriteResult(SettingsWriteOutcome.ScopeNotAvailable, "A write needs exactly one scope, User or Project.");

        ISettingsStore? store = GetStore(scope);

        if (store is null)
            return new SettingsWriteResult(SettingsWriteOutcome.ScopeNotAvailable, "There is no project file to write to.");

        List<KeyValuePair<string, JsonElement?>> items = [];

        // Every value is checked before the first is written, so a batch that has one bad value writes nothing.
        foreach ((SettingDescriptor descriptor, object? value) in values)
        {
            if (!descriptor.Scopes.HasFlag(scope))
                return new SettingsWriteResult(SettingsWriteOutcome.ScopeNotAvailable, $"The setting '{descriptor.Id}' does not allow the {scope} scope.");

            if (descriptor.ValidateValue(value) is { } reason)
                return new SettingsWriteResult(SettingsWriteOutcome.Invalid, reason);

            try
            {
                items.Add(new KeyValuePair<string, JsonElement?>(descriptor.Id, JsonSerializer.SerializeToElement(value, descriptor.ValueType, s_valueOptions)));
            }
            catch (Exception exception) when (exception is NotSupportedException or JsonException)
            {
                return new SettingsWriteResult(SettingsWriteOutcome.Invalid, exception.Message);
            }

            Track(descriptor);
        }

        if (items.Count == 0)
            return new SettingsWriteResult(SettingsWriteOutcome.Saved);

        SettingsWriteResult result = await store.SetValuesAsync(items, cancellationToken).ConfigureAwait(false);

        // The comparison runs once for the whole batch, so the listeners see every change of it together.
        if (result.Succeeded)
            Notify();

        return result;
    }

    public bool IsSet(SettingDescriptor descriptor, SettingScopes scope)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        ISettingsStore? store = GetStore(scope);

        return store is not null && descriptor.Scopes.HasFlag(scope) && TryRead(descriptor, store, out _);
    }

    /// <inheritdoc/>
    public Task<SettingsWriteResult> SetAsync<T>(SettingDescriptor<T> descriptor, T value, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        if (descriptor.ValidateValue(value) is { } reason)
            return Task.FromResult(new SettingsWriteResult(SettingsWriteOutcome.Invalid, reason));

        JsonElement element;

        try
        {
            element = JsonSerializer.SerializeToElement(value, s_valueOptions);
        }
        catch (Exception exception) when (exception is NotSupportedException or JsonException)
        {
            return Task.FromResult(new SettingsWriteResult(SettingsWriteOutcome.Invalid, exception.Message));
        }

        return WriteAsync(descriptor, scope, element, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<SettingsWriteResult> ResetAsync(SettingDescriptor descriptor, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        return WriteAsync(descriptor, scope, null, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<SettingsWriteResult> ResetValuesAsync(IReadOnlyList<SettingDescriptor> descriptors, SettingScopes scope = SettingScopes.User, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(descriptors);

        if (scope is not (SettingScopes.User or SettingScopes.Project))
            return new SettingsWriteResult(SettingsWriteOutcome.ScopeNotAvailable, "A write needs exactly one scope, User or Project.");

        ISettingsStore? store = GetStore(scope);

        if (store is null)
            return new SettingsWriteResult(SettingsWriteOutcome.ScopeNotAvailable, "There is no project file to write to.");

        List<KeyValuePair<string, JsonElement?>> items = [];

        foreach (SettingDescriptor descriptor in descriptors)
        {
            if (!descriptor.Scopes.HasFlag(scope))
                return new SettingsWriteResult(SettingsWriteOutcome.ScopeNotAvailable, $"The setting '{descriptor.Id}' does not allow the {scope} scope.");

            // A setting with no value in the file has nothing to remove, and the file is not written for it.
            if (TryRead(descriptor, store, out _))
            {
                items.Add(new KeyValuePair<string, JsonElement?>(descriptor.Id, null));
                Track(descriptor);
            }
        }

        if (items.Count == 0)
            return new SettingsWriteResult(SettingsWriteOutcome.Saved);

        SettingsWriteResult result = await store.SetValuesAsync(items, cancellationToken).ConfigureAwait(false);

        if (result.Succeeded)
            Notify();

        return result;
    }

    /// <inheritdoc/>
    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        // The stores raise Changed after each reload, which compares and notifies; two reloads give two comparisons, each with its own changes.
        await _userStore.ReloadAsync(cancellationToken).ConfigureAwait(false);

        if (_projectStore is not null)
            await _projectStore.ReloadAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public IDisposable Subscribe<T>(SettingDescriptor<T> descriptor, Action<T> handler)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(handler);

        Track(descriptor);

        void OnChanged(string id)
        {
            if (string.Equals(id, descriptor.Id, StringComparison.Ordinal))
                handler(Get(descriptor));
        }

        lock (_gate)
            _subscriptions.Add(OnChanged);

        return new Subscription(this, OnChanged);
    }

    /// <summary>
    /// Stops listening to the stores and the registry; the service is not used afterwards.
    /// </summary>
    public void Dispose()
    {
        _registry.Changed -= OnRegistryChanged;
        _userStore.Changed -= OnStoreChanged;

        if (_projectStore is not null)
            _projectStore.Changed -= OnStoreChanged;
    }

    private async Task<SettingsWriteResult> WriteAsync(SettingDescriptor descriptor, SettingScopes scope, JsonElement? element, CancellationToken cancellationToken)
    {
        if (scope is not (SettingScopes.User or SettingScopes.Project))
            return new SettingsWriteResult(SettingsWriteOutcome.ScopeNotAvailable, "A write needs exactly one scope, User or Project.");

        if (!descriptor.Scopes.HasFlag(scope))
            return new SettingsWriteResult(SettingsWriteOutcome.ScopeNotAvailable, $"The setting '{descriptor.Id}' does not allow the {scope} scope.");

        ISettingsStore? store = GetStore(scope);

        if (store is null)
            return new SettingsWriteResult(SettingsWriteOutcome.ScopeNotAvailable, "There is no project file to write to.");

        Track(descriptor);

        SettingsWriteResult result = await store.SetValueAsync(descriptor.Id, element, cancellationToken).ConfigureAwait(false);

        // A save that writes the document of the caller does not raise the store's own event, so the comparison runs here.
        if (result.Succeeded)
            Notify();

        return result;
    }

    private ISettingsStore? GetStore(SettingScopes scope)
        => scope switch
        {
            SettingScopes.User => _userStore,
            SettingScopes.Project => _projectStore,
            _ => null
        };

    private object? Resolve(SettingDescriptor descriptor)
    {
        if (_projectStore is not null && descriptor.Scopes.HasFlag(SettingScopes.Project) && TryRead(descriptor, _projectStore, out object? projectValue))
            return projectValue;

        if (descriptor.Scopes.HasFlag(SettingScopes.User) && TryRead(descriptor, _userStore, out object? userValue))
            return userValue;

        return descriptor.DefaultValue;
    }

    private bool TryRead(SettingDescriptor descriptor, ISettingsStore store, out object? value)
    {
        value = null;

        if (!store.Values.TryGetValue(descriptor.Id, out JsonElement element))
            return false;

        string warning;

        try
        {
            value = JsonSerializer.Deserialize(element, descriptor.ValueType, s_valueOptions);

            if (value is null && descriptor.ValueType.IsValueType)
            {
                warning = "the value is null";
            }
            else if (descriptor.ValidateValue(value) is { } reason)
            {
                warning = reason;
            }
            else
            {
                return true;
            }
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException or FormatException)
        {
            warning = exception.Message;
        }

        // One warning per file, id and value: a value that stays wrong must not fill the log on every read.
        bool firstTime;

        lock (_warned)
            firstTime = _warned.Add(store.FilePath + "|" + descriptor.Id + "|" + element.GetRawText());

        if (firstTime)
            _logger.LogWarning("The setting {Id} in {File} has a value that cannot be used ({Reason}); it is ignored and the next scope or the default applies.", descriptor.Id, store.FilePath, warning);

        value = null;

        return false;
    }

    private void Track(SettingDescriptor descriptor)
    {
        lock (_gate)
        {
            if (_known.TryAdd(descriptor.Id, descriptor))
                _snapshot[descriptor.Id] = Resolve(descriptor);
        }
    }

    private void OnRegistryChanged(object? sender, EventArgs e)
    {
        lock (_gate)
        {
            // New descriptors are known without an event; their first value is not a change. A descriptor that goes away stays known: a handler may still hold it.
            foreach (SettingDescriptor descriptor in _registry.Descriptors)
            {
                if (_known.TryAdd(descriptor.Id, descriptor))
                    _snapshot[descriptor.Id] = Resolve(descriptor);
            }
        }
    }

    // A list or an object is a new instance on every read, so values compare by their JSON text.
    private static bool ValuesEqual(object? left, object? right)
        => left is null || right is null
            ? left is null && right is null
            : left.Equals(right) || string.Equals(JsonSerializer.Serialize(left, s_valueOptions), JsonSerializer.Serialize(right, s_valueOptions), StringComparison.Ordinal);

    private void OnStoreChanged(object? sender, EventArgs e)
        => Notify();

    private void Notify()
    {
        List<string> changed = [];

        lock (_gate)
        {
            foreach ((string id, SettingDescriptor descriptor) in _known)
            {
                object? now = Resolve(descriptor);

                if (!ValuesEqual(_snapshot.GetValueOrDefault(id), now))
                {
                    _snapshot[id] = now;
                    changed.Add(id);
                }
            }
        }

        if (changed.Count == 0)
            return;

        // One hop to the thread of the application for the whole batch, so the handlers see the changes in order.
        if (_post is null)
            RaiseChanged(changed);
        else
            _post(() => RaiseChanged(changed));
    }

    private void RaiseChanged(List<string> changed)
    {
        foreach (string id in changed)
        {
            SettingChanged?.Invoke(this, new SettingChangedEventArgs(id));

            Action<string>[] handlers;

            lock (_gate)
                handlers = [.. _subscriptions];

            foreach (Action<string> handler in handlers)
                handler(id);
        }
    }

    private sealed class Subscription(SettingsService service, Action<string> handler) : IDisposable
    {
        private Action<string>? _handler = handler;

        public void Dispose()
        {
            Action<string>? toRemove = Interlocked.Exchange(ref _handler, null);

            if (toRemove is null)
                return;

            lock (service._gate)
                service._subscriptions.Remove(toRemove);
        }
    }
}
