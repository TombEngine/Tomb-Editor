using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace TombLib.Workbench.Settings;

/// <summary>
/// The default <see cref="ISettingsRegistry"/>: a list of descriptors with unique ids; thread-safe.
/// </summary>
public sealed class SettingsRegistry : ISettingsRegistry
{
    private readonly object _gate = new();
    private readonly List<SettingDescriptor> _descriptors = [];

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public IReadOnlyList<SettingDescriptor> Descriptors
    {
        get
        {
            lock (_gate)
                return [.. _descriptors];
        }
    }

    /// <inheritdoc/>
    public IDisposable Register(IEnumerable<SettingDescriptor> descriptors)
    {
        ArgumentNullException.ThrowIfNull(descriptors);

        SettingDescriptor[] batch = [.. descriptors];

        lock (_gate)
        {
            string[] clashes = [.. batch.GroupBy(static descriptor => descriptor.Id, StringComparer.Ordinal).Where(static group => group.Count() > 1).Select(static group => group.Key)
                .Concat(batch.Where(descriptor => _descriptors.Any(existing => string.Equals(existing.Id, descriptor.Id, StringComparison.Ordinal))).Select(static descriptor => descriptor.Id))
                .Distinct(StringComparer.Ordinal)];

            if (clashes.Length > 0)
                throw new InvalidOperationException("These setting ids are registered more than once: " + string.Join(", ", clashes));

            _descriptors.AddRange(batch);
        }

        Changed?.Invoke(this, EventArgs.Empty);

        return new Registration(this, batch);
    }

    /// <inheritdoc/>
    public SettingDescriptor? Find(string id)
    {
        lock (_gate)
            return _descriptors.FirstOrDefault(descriptor => string.Equals(descriptor.Id, id, StringComparison.Ordinal));
    }

    private void Remove(SettingDescriptor[] batch)
    {
        bool removed;

        lock (_gate)
            removed = _descriptors.RemoveAll(descriptor => batch.Contains(descriptor)) > 0;

        if (removed)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Registration(SettingsRegistry registry, SettingDescriptor[] batch) : IDisposable
    {
        private SettingDescriptor[]? _batch = batch;

        public void Dispose()
        {
            SettingDescriptor[]? toRemove = Interlocked.Exchange(ref _batch, null);

            if (toRemove is not null)
                registry.Remove(toRemove);
        }
    }
}
