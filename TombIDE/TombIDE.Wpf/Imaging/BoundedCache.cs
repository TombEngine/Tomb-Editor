using System;
using System.Collections.Generic;

namespace TombIDE.Wpf.Imaging;

/// <summary>
/// A cache that keeps the most recently used entries up to a number and lets go of the others, so that a long session over many projects does not hold the icons of every path it ever saw. It is safe
/// for any thread.
/// </summary>
/// <typeparam name="TKey">The type of the key.</typeparam>
/// <typeparam name="TValue">The type of the value.</typeparam>
internal sealed class BoundedCache<TKey, TValue>
	where TKey : notnull
{
	private readonly int _capacity;
	private readonly Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>> _entries;
	private readonly LinkedList<KeyValuePair<TKey, TValue>> _order = new();
	private readonly object _lock = new();

	/// <summary>
	/// Creates the cache.
	/// </summary>
	/// <param name="capacity">The most entries that it keeps.</param>
	/// <param name="comparer">Compares the keys, or <see langword="null"/> for the default comparison.</param>
	public BoundedCache(int capacity, IEqualityComparer<TKey>? comparer = null)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

		_capacity = capacity;
		_entries = new Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>>(comparer);
	}

	/// <summary>Gets the number of entries that are kept.</summary>
	public int Count
	{
		get
		{
			lock (_lock)
				return _entries.Count;
		}
	}

	/// <summary>
	/// Gets an entry and marks it as the most recently used.
	/// </summary>
	/// <param name="key">The key.</param>
	/// <param name="value">The value.</param>
	/// <returns><see langword="true"/> when the entry is kept.</returns>
	public bool TryGet(TKey key, out TValue value)
	{
		lock (_lock)
		{
			if (!_entries.TryGetValue(key, out LinkedListNode<KeyValuePair<TKey, TValue>>? node))
			{
				value = default!;

				return false;
			}

			_order.Remove(node);
			_order.AddFirst(node);

			value = node.Value.Value;

			return true;
		}
	}

	/// <summary>
	/// Keeps an entry as the most recently used; the least recently used one goes when the cache is full.
	/// </summary>
	/// <param name="key">The key.</param>
	/// <param name="value">The value.</param>
	public void Set(TKey key, TValue value)
	{
		lock (_lock)
		{
			if (_entries.Remove(key, out LinkedListNode<KeyValuePair<TKey, TValue>>? old))
				_order.Remove(old);

			_entries[key] = _order.AddFirst(new KeyValuePair<TKey, TValue>(key, value));

			Trim();
		}
	}

	/// <summary>
	/// Keeps an entry unless one is kept for the key already, and marks the kept entry as the most recently used. Callers that computed a value for the same key at the same time all get
	/// the one value that is kept.
	/// </summary>
	/// <param name="key">The key.</param>
	/// <param name="value">The value to keep when the key has none.</param>
	/// <returns>The value that is kept for the key.</returns>
	public TValue GetOrAdd(TKey key, TValue value)
	{
		lock (_lock)
		{
			if (_entries.TryGetValue(key, out LinkedListNode<KeyValuePair<TKey, TValue>>? node))
			{
				_order.Remove(node);
				_order.AddFirst(node);

				return node.Value.Value;
			}

			_entries[key] = _order.AddFirst(new KeyValuePair<TKey, TValue>(key, value));
			Trim();

			return value;
		}
	}

	// Lets go of the least recently used entries beyond the capacity; the caller holds the lock.
	private void Trim()
	{
		while (_entries.Count > _capacity && _order.Last is { } last)
		{
			_order.RemoveLast();
			_ = _entries.Remove(last.Value.Key);
		}
	}
}
