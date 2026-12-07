using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.Commands;

/// <summary>
/// The catalog of a host as its runner sees it: the same commands, listed in the order of a <see cref="CommandMenuLayout"/>, because the menu surface follows the order of the catalog.
/// </summary>
internal sealed class MenuOrderedCatalog(MutableCommandCatalog inner, CommandMenuLayout layout) : INotifyingCommandCatalog
{
    private readonly object _gate = new();

    private IReadOnlyList<CommandDescriptor>? _source;
    private IReadOnlyList<CommandDescriptor> _ordered = [];

    /// <inheritdoc />
    public event EventHandler<CommandsChangedEventArgs>? CommandsChanged
    {
        add => inner.CommandsChanged += value;
        remove => inner.CommandsChanged -= value;
    }

    /// <inheritdoc />
    public IReadOnlyList<CommandDescriptor> Descriptors
    {
        get
        {
            IReadOnlyList<CommandDescriptor> current = inner.Descriptors;

            lock (_gate)
            {
                // The catalog gives the same list until it changes, so the order is made once for each change.
                if (!ReferenceEquals(current, _source))
                {
                    _ordered = layout.Order(current);
                    _source = current;
                }

                return _ordered;
            }
        }
    }

    /// <inheritdoc />
    public bool TryGetDescriptor(string id, [NotNullWhen(true)] out CommandDescriptor? descriptor)
        => inner.TryGetDescriptor(id, out descriptor);
}
