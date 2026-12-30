using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// What the extensions show in the status bar of the program, and which of it the user has hidden. The extensions change it on any thread, and the bar reads it on the UI thread.
/// </summary>
public sealed class ExtensionStatusItems
{
    private readonly ExtensionHost _host;
    private readonly IExtensionSettings _settings;
    private readonly IUiDispatcher? _dispatcher;
    private readonly object _gate = new();

    // By the id of the extension; null for one that has taken its item back.
    private readonly Dictionary<string, StatusItem?> _items = new(StringComparer.OrdinalIgnoreCase);

    private bool _isAnnounced;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionStatusItems"/> class and starts listening.
    /// </summary>
    /// <param name="host">Knows which extensions run.</param>
    /// <param name="settings">Holds which items the user has hidden.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to tell of a change at once.</param>
    public ExtensionStatusItems(ExtensionHost host, IExtensionSettings settings, IUiDispatcher? dispatcher = null)
    {
        _host = host;
        _settings = settings;
        _dispatcher = dispatcher;

        settings.HiddenStatusItemsChanged += Announce;
    }

    /// <summary>Raised on the UI thread after items or the choice of the user changed, once for changes that follow each other quickly.</summary>
    public event Action? Changed;

    /// <summary>
    /// Gets the items of the extensions that run, also those that the user has hidden, from the left to the right of the bar. It is read on the UI thread.
    /// </summary>
    public IReadOnlyList<ExtensionStatusItem> All
    {
        get
        {
            KeyValuePair<string, StatusItem?>[] items;

            lock (_gate)
                items = [.. _items];

            return
            [
                .. items
                    .Where(static pair => pair.Value is not null)
                    .Join(_host.Running, static pair => pair.Key, static extension => extension.Manifest.Id, static (pair, extension) => new ExtensionStatusItem(extension, pair.Value!), StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(static item => item.Item.Order)
                    .ThenBy(static item => item.Id, StringComparer.OrdinalIgnoreCase)
            ];
        }
    }

    /// <summary>
    /// Gets the service that an extension names in its constructor.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The place of the extension in the bar.</returns>
    public IExtensionStatusBar For(ExtensionManifest extension)
        => new Place(this, extension.Id);

    /// <summary>
    /// Tells whether the user has something to choose about the item of an extension: it has shown one in this run of the program, or the user has hidden it.
    /// </summary>
    /// <param name="id">The id of the extension.</param>
    /// <returns><see langword="true"/> when there is something to show or hide.</returns>
    public bool HasItem(string id)
    {
        lock (_gate)
        {
            if (_items.ContainsKey(id))
                return true;
        }

        return IsHidden(id);
    }

    /// <summary>
    /// Tells whether the user has hidden the item of an extension.
    /// </summary>
    /// <param name="id">The id of the extension.</param>
    /// <returns><see langword="true"/> when it is hidden.</returns>
    public bool IsHidden(string id)
        => _settings.HiddenStatusItems.Contains(id, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Hides the item of an extension or shows it again, as the user wants it.
    /// </summary>
    /// <param name="id">The id of the extension.</param>
    /// <param name="isHidden">Whether it is hidden.</param>
    /// <returns>A task that ends when the choice is stored.</returns>
    public Task SetHiddenAsync(string id, bool isHidden)
    {
        IEnumerable<string> others = _settings.HiddenStatusItems.Where(other => !string.Equals(other, id, StringComparison.OrdinalIgnoreCase));

        return _settings.SetHiddenStatusItemsAsync(isHidden ? [.. others, id] : [.. others]);
    }

    private void Set(string id, StatusItem? item)
    {
        lock (_gate)
        {
            if (_items.TryGetValue(id, out StatusItem? before) ? before == item : item is null)
                return;

            _items[id] = item;
        }

        Announce();
    }

    // An extension can change its item many times in a second. Only one notice waits at a time, and it comes after what the user does, so the program goes on as fast as without it.
    private void Announce()
    {
        if (_dispatcher is null)
        {
            Changed?.Invoke();
            return;
        }

        lock (_gate)
        {
            if (_isAnnounced)
                return;

            _isAnnounced = true;
        }

        _dispatcher.PostNotice(Tell, UiDispatcherPriority.Background);
    }

    private void Tell()
    {
        lock (_gate)
            _isAnnounced = false;

        Changed?.Invoke();
    }

    private sealed class Place(ExtensionStatusItems items, string id) : IExtensionStatusBar
    {
        public void Show(StatusItem item)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Text);
            items.Set(id, item);
        }

        public void Hide()
            => items.Set(id, null);
    }
}
