using Nickelony.Toolkit.QuickPick;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Presentation.Shell.CommandCenter;

/// <summary>
/// A provider of the Scripting Studio as the Command Center offers it: the Script page comes to the front before the studio accepts an item, because the studio acts on its documents (a go to, a
/// symbol, a command) and the user must see where it went. Everything else is the provider's own.
/// </summary>
public sealed class StudioQuickPickProvider : IQuickPickProvider
{
	private readonly IQuickPickProvider _inner;
	private readonly Action _showScriptPage;
	private readonly IReadOnlySet<string> _leftOut;

	/// <summary>
	/// Creates the provider.
	/// </summary>
	/// <param name="inner">The provider of the studio.</param>
	/// <param name="showScriptPage">Brings the Script page of the session in front, or does nothing when it is there.</param>
	/// <param name="leftOut">The keys of the items that the list leaves out (a command that the shell offers under its own key), or <see langword="null"/> for none.</param>
	public StudioQuickPickProvider(IQuickPickProvider inner, Action showScriptPage, IReadOnlySet<string>? leftOut = null)
	{
		_inner = inner;
		_showScriptPage = showScriptPage;
		_leftOut = leftOut ?? new HashSet<string>();
	}

	/// <inheritdoc/>
	public string Prefix => _inner.Prefix;

	/// <inheritdoc/>
	public string Name => _inner.Name;

	/// <inheritdoc/>
	public string Placeholder => _inner.Placeholder;

	/// <inheritdoc/>
	public string EmptyText => _inner.EmptyText;

	/// <inheritdoc/>
	public QuickPickFilterMode FilterMode => _inner.FilterMode;

	/// <inheritdoc/>
	public QuickPickGroup? RecentGroup => _inner.RecentGroup;

	/// <inheritdoc/>
	public TimeSpan? QueryDebounceDelay => _inner.QueryDebounceDelay;

	/// <inheritdoc/>
	public string? InitialActiveKey => _inner.InitialActiveKey;

	/// <inheritdoc/>
	public event EventHandler? ItemsChanged
	{
		add => _inner.ItemsChanged += value;
		remove => _inner.ItemsChanged -= value;
	}

	/// <inheritdoc/>
	public string GetFilterText(string query)
		=> _inner.GetFilterText(query);

	/// <inheritdoc/>
	public async Task<IReadOnlyList<QuickPickItem>> GetItemsAsync(QuickPickRequest request, CancellationToken cancellationToken = default)
	{
		IReadOnlyList<QuickPickItem> items = await _inner.GetItemsAsync(request, cancellationToken).ConfigureAwait(false);

		return _leftOut.Count == 0 ? items : [.. items.Where(item => !_leftOut.Contains(item.Key))];
	}

	/// <inheritdoc/>
	public Task AcceptAsync(QuickPickAcceptRequest request, CancellationToken cancellationToken = default)
	{
		_showScriptPage();

		return _inner.AcceptAsync(request, cancellationToken);
	}

	/// <inheritdoc/>
	public void Preview(QuickPickItem item)
		=> _inner.Preview(item);

	/// <inheritdoc/>
	public void CancelPreview()
		=> _inner.CancelPreview();

	/// <inheritdoc/>
	public void OnDeactivated()
		=> _inner.OnDeactivated();
}
