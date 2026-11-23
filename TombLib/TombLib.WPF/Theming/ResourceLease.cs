using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace TombLib.WPF.Theming;

/// <summary>
/// Writes keys into a dictionary of resources and puts the dictionary back when it is disposed: a key that was not there is removed, a key that was is written again.
/// </summary>
/// <remarks>
/// Only the keys of the dictionary itself count as "there". <see cref="ResourceDictionary.Contains"/> also finds a key of a merged dictionary, which is not this dictionary's to
/// put back.
/// </remarks>
/// <param name="resources">The dictionary that the lease writes to.</param>
public sealed class ResourceLease(ResourceDictionary resources) : IDisposable
{
    private readonly List<(object Key, bool Existed, object? Previous)> _written = [];

    /// <summary>
    /// Writes a key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public void Set(object key, object value)
    {
        bool existed = resources.Keys.Cast<object>().Contains(key);

        _written.Add((key, existed, existed ? resources[key] : null));
        resources[key] = value;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        for (int index = _written.Count - 1; index >= 0; index--)
        {
            (object key, bool existed, object? previous) = _written[index];

            if (existed)
                resources[key] = previous;
            else
                resources.Remove(key);
        }

        _written.Clear();
    }
}

/// <summary>
/// Disposes its leases in the order given, so a lease whose colours depend on others goes first.
/// </summary>
/// <param name="leases">The leases.</param>
public sealed class CompositeLease(params IDisposable[] leases) : IDisposable
{
    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (IDisposable lease in leases)
            lease.Dispose();
    }
}
