using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TombLib.Scripting.Languages;

/// <summary>
/// A feature set that owns the backends it was created with and disposes them when the binding goes away.
/// </summary>
/// <remarks>
/// A language creates its backends (a language server provider, an analysis host), builds the
/// <see cref="LanguageFeatures"/> over them and hands both to this class, so each language does not repeat the
/// disposal code. Backends are disposed in reverse order of creation, asynchronously when they support it. Disposing
/// twice is safe.
/// </remarks>
public sealed class LanguageFeatureSet : ILanguageFeatureSet
{
	private readonly object[] _owned;

	private bool _disposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="LanguageFeatureSet"/> class.
	/// </summary>
	/// <param name="features">The providers of the binding.</param>
	/// <param name="owned">
	/// The backends this set disposes, in order of creation; each implements <see cref="IAsyncDisposable"/> or
	/// <see cref="IDisposable"/>.
	/// </param>
	/// <exception cref="ArgumentException">An entry of <paramref name="owned"/> implements neither disposal interface.</exception>
	public LanguageFeatureSet(LanguageFeatures features, params object[] owned)
	{
		foreach (object backend in owned)
		{
			if (backend is not (IAsyncDisposable or IDisposable))
				throw new ArgumentException($"{backend.GetType().Name} implements neither IAsyncDisposable nor IDisposable.", nameof(owned));
		}

		Features = features;
		_owned = [.. owned];
	}

	/// <inheritdoc/>
	public LanguageFeatures Features { get; }

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		if (_disposed)
			return;

		_disposed = true;

		List<Exception>? failures = null;

		for (int i = _owned.Length - 1; i >= 0; i--)
		{
			try
			{
				if (_owned[i] is IAsyncDisposable asyncDisposable)
					await asyncDisposable.DisposeAsync().ConfigureAwait(false);
				else
					((IDisposable)_owned[i]).Dispose();
			}
			catch (Exception exception)
			{
				(failures ??= []).Add(exception);
			}
		}

		if (failures is not null)
			throw new AggregateException("A backend of the feature set failed to dispose.", failures);
	}
}
