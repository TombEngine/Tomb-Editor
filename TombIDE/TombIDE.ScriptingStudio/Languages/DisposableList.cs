using System;
using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.Languages;

/// <summary>
/// Holds the registrations of a module and undoes them last in, first out when it is disposed.
/// </summary>
internal sealed class DisposableList : IDisposable
{
	private readonly List<IDisposable> _items = [];

	private bool _isDisposed;

	/// <summary>
	/// Adds a registration.
	/// </summary>
	/// <param name="item">The registration.</param>
	/// <returns>The registration, so a caller can keep it.</returns>
	public T Add<T>(T item)
		where T : IDisposable
	{
		_items.Add(item);

		return item;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		for (int i = _items.Count - 1; i >= 0; i--)
			_items[i].Dispose();

		_items.Clear();
	}
}
