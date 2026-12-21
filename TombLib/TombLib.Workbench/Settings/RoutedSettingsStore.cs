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
/// One <see cref="ISettingsStore"/> over several files: each id belongs to the first route whose rule takes it, and every other id to the main store.
/// </summary>
/// <remarks>
/// <para>
/// An application keeps what the user chooses apart from what it remembers by itself (window places, layouts, recent files) this way: the choices stay in a short
/// file that a person can read and edit, and the state that changes on every close goes to a file of its own, while the program reads both through one
/// <see cref="ISettings"/>.
/// </para>
/// <para>
/// A value is read only from the file of its id; an id that a hand edit put into another file is ignored there and written back untouched. A write of several values
/// writes each file once. It is not atomic across files: when a file refuses the write after another file took its part, the result says why and the part that
/// was written stays.
/// </para>
/// </remarks>
public sealed class RoutedSettingsStore : ISettingsStore
{
    private readonly ISettingsStore _main;
    private readonly IReadOnlyList<SettingsStoreRoute> _routes;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoutedSettingsStore"/> class.
    /// </summary>
    /// <param name="main">The store of every id that no route takes; its path is <see cref="FilePath"/>.</param>
    /// <param name="routes">The routes, tried in order.</param>
    public RoutedSettingsStore(ISettingsStore main, IReadOnlyList<SettingsStoreRoute> routes)
    {
        _main = main;
        _routes = routes;
        Values = new RoutedValues(this);

        foreach (ISettingsStore store in Stores)
            store.Changed += OnStoreChanged;
    }

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public string FilePath => _main.FilePath;

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, JsonElement> Values { get; }

    /// <inheritdoc/>
    /// <remarks>The reasons of every store that refuses its file, one after the other.</remarks>
    public string? RejectionReason
    {
        get
        {
            string[] reasons = [.. Stores.Select(static store => store.RejectionReason).OfType<string>()];

            return reasons.Length == 0 ? null : string.Join(" ", reasons);
        }
    }

    /// <summary>
    /// Gets every store: the main store first, then the store of each route.
    /// </summary>
    public IEnumerable<ISettingsStore> Stores
        => _routes.Select(static route => route.Store).Prepend(_main);

    /// <summary>
    /// Gets the store that holds an id.
    /// </summary>
    /// <param name="id">The flat id.</param>
    /// <returns>The store of the first route that takes the id, or the main store.</returns>
    public ISettingsStore GetStore(string id)
        => _routes.FirstOrDefault(route => route.Takes(id))?.Store ?? _main;

    /// <inheritdoc/>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        foreach (ISettingsStore store in Stores)
            await store.LoadAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        foreach (ISettingsStore store in Stores)
            await store.ReloadAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<SettingsWriteResult> SetValueAsync(string id, JsonElement? value, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        return GetStore(id).SetValueAsync(id, value, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<KeyValuePair<string, JsonElement?>> values, CancellationToken cancellationToken = default)
    {
        foreach ((string id, _) in values)
            ArgumentException.ThrowIfNullOrWhiteSpace(id);

        List<IGrouping<ISettingsStore, KeyValuePair<string, JsonElement?>>> parts = [.. values.GroupBy(pair => GetStore(pair.Key))];

        // A file that is refused takes no write, so nothing is written when one of the files of the batch is refused.
        foreach (IGrouping<ISettingsStore, KeyValuePair<string, JsonElement?>> part in parts)
        {
            if (part.Key.RejectionReason is { } rejected)
                return new SettingsWriteResult(SettingsWriteOutcome.Rejected, rejected);
        }

        foreach (IGrouping<ISettingsStore, KeyValuePair<string, JsonElement?>> part in parts)
        {
            SettingsWriteResult result = await part.Key.SetValuesAsync([.. part], cancellationToken).ConfigureAwait(false);

            if (!result.Succeeded)
                return result;
        }

        return new SettingsWriteResult(SettingsWriteOutcome.Saved);
    }

    private void OnStoreChanged(object? sender, EventArgs e)
        => Changed?.Invoke(this, EventArgs.Empty);

    // The values of every store, each id read from its own store only. A lookup asks one store and builds nothing, because the settings service reads a value on every Get.
    private sealed class RoutedValues(RoutedSettingsStore owner) : IReadOnlyDictionary<string, JsonElement>
    {
        public int Count => Pairs().Count();

        public IEnumerable<string> Keys => Pairs().Select(static pair => pair.Key);

        IEnumerable<JsonElement> IReadOnlyDictionary<string, JsonElement>.Values => Pairs().Select(static pair => pair.Value);

        public JsonElement this[string key]
            => TryGetValue(key, out JsonElement value) ? value : throw new KeyNotFoundException("The settings hold no value for '" + key + "'.");

        public bool ContainsKey(string key)
            => TryGetValue(key, out _);

        public bool TryGetValue(string key, [MaybeNullWhen(false)] out JsonElement value)
            => owner.GetStore(key).Values.TryGetValue(key, out value);

        public IEnumerator<KeyValuePair<string, JsonElement>> GetEnumerator()
            => Pairs().GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator()
            => GetEnumerator();

        private IEnumerable<KeyValuePair<string, JsonElement>> Pairs()
            => owner.Stores.SelectMany(store => store.Values.Where(pair => ReferenceEquals(owner.GetStore(pair.Key), store)));
    }
}

/// <summary>
/// A file of a <see cref="RoutedSettingsStore"/> and the ids that it holds.
/// </summary>
/// <param name="Takes">Tells whether an id belongs to the file.</param>
/// <param name="Store">The store of the file.</param>
public sealed record SettingsStoreRoute(Func<string, bool> Takes, ISettingsStore Store)
{
    /// <summary>
    /// Makes a route of the ids that start with a prefix, such as <c>state.</c>.
    /// </summary>
    /// <param name="prefix">The start of the ids, compared by ordinal.</param>
    /// <param name="store">The store of the file.</param>
    /// <returns>The route.</returns>
    public static SettingsStoreRoute ForPrefix(string prefix, ISettingsStore store)
    {
        ArgumentException.ThrowIfNullOrEmpty(prefix);

        return new SettingsStoreRoute(id => id.StartsWith(prefix, StringComparison.Ordinal), store);
    }
}
