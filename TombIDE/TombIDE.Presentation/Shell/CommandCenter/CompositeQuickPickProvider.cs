using Nickelony.Toolkit.QuickPick;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Presentation.Shell.CommandCenter;

/// <summary>
/// One mode over the items of several providers: the commands of the shell and the commands of the Scripting Studio in the <c>&gt;</c> mode, in one list. The first provider is the primary one: its
/// prefix, name, placeholder and filter belong to the mode. Each item is accepted by the provider that listed it.
/// </summary>
public sealed class CompositeQuickPickProvider : IQuickPickProvider
{
	private readonly IReadOnlyList<IQuickPickProvider> _providers;
	private readonly Dictionary<string, IQuickPickProvider> _owners = new(StringComparer.Ordinal);
	private readonly object _gate = new();

	/// <summary>
	/// Creates the provider.
	/// </summary>
	/// <param name="providers">The providers, the primary one first; at least one.</param>
	public CompositeQuickPickProvider(IReadOnlyList<IQuickPickProvider> providers)
	{
		ArgumentOutOfRangeException.ThrowIfZero(providers.Count);

		_providers = providers;
	}

	/// <inheritdoc/>
	public string Prefix => Primary.Prefix;

	/// <inheritdoc/>
	public string Name => Primary.Name;

	/// <inheritdoc/>
	public string Placeholder => Primary.Placeholder;

	/// <inheritdoc/>
	public string EmptyText => Primary.EmptyText;

	/// <inheritdoc/>
	public QuickPickFilterMode FilterMode => Primary.FilterMode;

	/// <inheritdoc/>
	public QuickPickGroup? RecentGroup => Primary.RecentGroup;

	/// <inheritdoc/>
	public TimeSpan? QueryDebounceDelay => Primary.QueryDebounceDelay;

	/// <inheritdoc/>
	public string? InitialActiveKey => Primary.InitialActiveKey;

	/// <inheritdoc/>
	public event EventHandler? ItemsChanged
	{
		add
		{
			foreach (IQuickPickProvider provider in _providers)
				provider.ItemsChanged += value;
		}
		remove
		{
			foreach (IQuickPickProvider provider in _providers)
				provider.ItemsChanged -= value;
		}
	}

	private IQuickPickProvider Primary => _providers[0];

	/// <inheritdoc/>
	public string GetFilterText(string query)
		=> Primary.GetFilterText(query);

	/// <inheritdoc/>
	public async Task<IReadOnlyList<QuickPickItem>> GetItemsAsync(QuickPickRequest request, CancellationToken cancellationToken = default)
	{
		var items = new List<QuickPickItem>();
		var owners = new Dictionary<string, IQuickPickProvider>(StringComparer.Ordinal);

		foreach (IQuickPickProvider provider in _providers)
		{
			foreach (QuickPickItem item in await provider.GetItemsAsync(request, cancellationToken).ConfigureAwait(true))
			{
				// The first provider keeps a key that two of them list.
				if (owners.TryAdd(item.Key, provider))
					items.Add(item);
			}
		}

		lock (_gate)
		{
			_owners.Clear();

			foreach ((string key, IQuickPickProvider provider) in owners)
				_owners[key] = provider;
		}

		return items;
	}

	/// <inheritdoc/>
	public Task AcceptAsync(QuickPickAcceptRequest request, CancellationToken cancellationToken = default)
		=> OwnerOf(request.Item).AcceptAsync(request, cancellationToken);

	/// <inheritdoc/>
	public void Preview(QuickPickItem item)
		=> OwnerOf(item).Preview(item);

	/// <inheritdoc/>
	public void CancelPreview()
	{
		foreach (IQuickPickProvider provider in _providers)
			provider.CancelPreview();
	}

	/// <inheritdoc/>
	public void OnDeactivated()
	{
		foreach (IQuickPickProvider provider in _providers)
			provider.OnDeactivated();
	}

	private IQuickPickProvider OwnerOf(QuickPickItem item)
	{
		lock (_gate)
			return _owners.TryGetValue(item.Key, out IQuickPickProvider? owner) ? owner : Primary;
	}
}
