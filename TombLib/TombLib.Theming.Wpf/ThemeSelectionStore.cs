using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Theming.Wpf;

/// <summary>
/// Makes <see cref="IThemeSelectionStore"/> adapters for the settings of an application.
/// </summary>
public static class ThemeSelectionStore
{
    /// <summary>
    /// Makes a store from two delegates, for an application whose settings are a property of a configuration object.
    /// </summary>
    /// <param name="load">Reads the stored identity.</param>
    /// <param name="save">Writes the identity.</param>
    /// <returns>The store.</returns>
    public static IThemeSelectionStore FromDelegates(Func<string?> load, Func<string, CancellationToken, ValueTask> save)
    {
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(save);

        return new DelegateStore(load, save);
    }

    /// <summary>
    /// Makes a store that keeps the identity in memory, for tests and for hosts that persist nothing.
    /// </summary>
    /// <param name="initialId">The identity that the store holds at the start, or <see langword="null"/> for none.</param>
    /// <returns>The store.</returns>
    public static IThemeSelectionStore InMemory(string? initialId = null)
        => new MemoryStore(initialId);

    private sealed class DelegateStore(Func<string?> load, Func<string, CancellationToken, ValueTask> save) : IThemeSelectionStore
    {
        public string? Load()
            => load();

        public ValueTask SaveAsync(string id, CancellationToken cancellationToken = default)
            => save(id, cancellationToken);
    }

    private sealed class MemoryStore(string? initialId) : IThemeSelectionStore
    {
        private string? _id = initialId;

        public string? Load()
            => _id;

        public ValueTask SaveAsync(string id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _id = id;

            return ValueTask.CompletedTask;
        }
    }
}
