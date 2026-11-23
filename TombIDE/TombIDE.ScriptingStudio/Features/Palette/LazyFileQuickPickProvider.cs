using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.QuickPick.Files;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Features.Palette;

/// <summary>
/// The files mode that makes its provider when the palette first asks for it: the provider walks the script folder and watches it, which a studio that never opens the
/// palette in the files mode should not do.
/// </summary>
/// <param name="create">Makes the provider.</param>
internal sealed class LazyFileQuickPickProvider(Func<FileQuickPickProvider> create) : IQuickPickProvider, IDisposable
{
	// Made once, whichever thread asks first (the palette queries from the pool as well as from the UI thread), and never made by a dispose.
	private readonly Lazy<FileQuickPickProvider> _inner = new(create);

	private bool _isDisposed;

	/// <summary>
	/// Gets a value indicating whether the provider was made.
	/// </summary>
	public bool IsCreated => _inner.IsValueCreated;

	/// <summary>
	/// Gets the prefix of the mode: none, because the files mode is the default one. It is answered without making the provider (the host reads it when the mode is added).
	/// </summary>
	public string Prefix => string.Empty;

	/// <summary>
	/// Gets the prefix that the library provider reports, which makes the provider (for the test that watches the libraries for a moved prefix).
	/// </summary>
	internal string LibraryPrefix => Inner.Prefix;

	/// <inheritdoc/>
	public string Name => Inner.Name;

	/// <inheritdoc/>
	public string Placeholder => Inner.Placeholder;

	/// <inheritdoc/>
	public QuickPickFilterMode FilterMode => Inner.FilterMode;

	/// <inheritdoc/>
	public QuickPickGroup? RecentGroup => Inner.RecentGroup;

	/// <inheritdoc/>
	public string? EmptyText => Inner.EmptyText;

	/// <inheritdoc/>
	public string GetFilterText(string query)
		=> Inner.GetFilterText(query);

	/// <inheritdoc/>
	public Task<IReadOnlyList<QuickPickItem>> GetItemsAsync(QuickPickRequest request, CancellationToken cancellationToken)
		=> Inner.GetItemsAsync(request, cancellationToken);

	/// <inheritdoc/>
	public Task AcceptAsync(QuickPickAcceptRequest request, CancellationToken cancellationToken)
		=> Inner.AcceptAsync(request, cancellationToken);

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		if (_inner.IsValueCreated)
			_inner.Value.Dispose();
	}

	private FileQuickPickProvider Inner
	{
		get
		{
			ObjectDisposedException.ThrowIf(_isDisposed, this);

			return _inner.Value;
		}
	}
}
