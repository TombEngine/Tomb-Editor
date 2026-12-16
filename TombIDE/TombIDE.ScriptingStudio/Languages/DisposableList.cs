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
	/// Makes a list and fills it; when the filling throws, what it added so far is disposed before the exception goes on, so a module that fails halfway leaves nothing registered.
	/// </summary>
	/// <param name="fill">Adds the registrations.</param>
	/// <returns>The list.</returns>
	public static DisposableList Create(Action<DisposableList> fill)
	{
		var list = new DisposableList();

		try
		{
			fill(list);
		}
		catch
		{
			list.Dispose();

			throw;
		}

		return list;
	}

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

		// One registration that fails to dispose does not keep the others registered; the failures are reported together once all were tried.
		List<Exception>? failures = null;

		for (int i = _items.Count - 1; i >= 0; i--)
		{
			try
			{
				_items[i].Dispose();
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				(failures ??= []).Add(exception);
			}
		}

		_items.Clear();

		if (failures is not null)
			throw new AggregateException("A registration of a module did not dispose cleanly.", failures);
	}
}
