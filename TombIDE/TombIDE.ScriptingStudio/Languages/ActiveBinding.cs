using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;
using TombLib.Scripting;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombIDE.ScriptingStudio.Languages;

/// <summary>
/// One language binding of the project that the studio activated: the binding of the engine profile, the language and the module that serve it, its typed
/// options, and the feature set that it owns (plan T35).
/// </summary>
/// <remarks>
/// <para>
/// The feature set is created on first use, on the UI thread, and disposed with the binding: a language never starts a server or an analysis
/// host before something asks for its features. Two bindings of one language have separate feature sets (<see cref="Key"/> tells them apart).
/// </para>
/// </remarks>
internal sealed class ActiveBinding : IAsyncDisposable
{
	private readonly LanguageBindingContext _context;

	private ILanguageFeatureSet? _features;
	private bool _isDisposed;
	private bool _isRecreating;

	/// <summary>
	/// Initializes a new instance of the <see cref="ActiveBinding"/> class.
	/// </summary>
	/// <param name="binding">The binding of the engine profile.</param>
	/// <param name="module">The module that serves the language of the binding.</param>
	/// <param name="options">The typed options of the binding, from <see cref="IScriptLanguage.ParseOptions"/>.</param>
	/// <param name="context">What the binding sees.</param>
	public ActiveBinding(LanguageBinding binding, IStudioLanguageModule module, object? options, LanguageBindingContext context)
	{
		Binding = binding;
		Module = module;
		Options = options;
		_context = context;
	}

	/// <summary>
	/// Occurs on the UI thread after the feature set was created, so a part of the studio that wants the providers of every binding (the Problems list) can
	/// attach to it without forcing it into existence.
	/// </summary>
	public event EventHandler? FeaturesCreated;

	/// <summary>
	/// Occurs on the UI thread before the feature set is disposed.
	/// </summary>
	public event EventHandler? FeaturesDisposing;

	/// <summary>
	/// Gets the binding of the engine profile.
	/// </summary>
	public LanguageBinding Binding { get; }

	/// <summary>
	/// Gets the identity of the binding: its language and its root folder.
	/// </summary>
	public BindingKey Key => Binding.Key;

	/// <summary>
	/// Gets the module that serves the language of the binding.
	/// </summary>
	public IStudioLanguageModule Module { get; }

	/// <summary>
	/// Gets the language of the binding.
	/// </summary>
	public IScriptLanguage Language => Module.Language;

	/// <summary>
	/// Gets the typed options of the binding, or <see langword="null"/> when the language has none.
	/// </summary>
	public object? Options { get; }

	/// <summary>
	/// Gets the full path of the folder that the binding is rooted at.
	/// </summary>
	public string Root => _context.BindingRoot;

	/// <summary>
	/// Gets what the binding sees.
	/// </summary>
	public LanguageBindingContext Context => _context;

	/// <summary>
	/// Gets a value indicating whether the feature set exists.
	/// </summary>
	public bool HasFeatures => _features is not null;

	/// <summary>
	/// Gets the feature set of the binding, and creates it when nothing asked for it before.
	/// </summary>
	/// <returns>The feature set; while the feature set is recreated, a set with no providers (the caller rebinds its views when the restart ends).</returns>
	/// <exception cref="ObjectDisposedException">The binding is disposed.</exception>
	public ILanguageFeatureSet GetFeatures()
	{
		ObjectDisposedException.ThrowIf(_isDisposed, this);

		if (_features is not null)
			return _features;

		// The old backends are still stopping: a second one must not start beside them.
		if (_isRecreating)
			return EmptyFeatureSet.Instance;

		_features = Language.CreateFeatures(_context);
		FeaturesCreated?.Invoke(this, EventArgs.Empty);

		return _features;
	}

	/// <summary>
	/// Ends the feature set that exists and creates a new one: the restart of a language server (the setting that serves the language is read again).
	/// </summary>
	/// <returns>A task that completes when the old backends are released and the new feature set exists; it does nothing when the features were never created or a restart is already running, and it creates nothing when the binding is disposed meanwhile.</returns>
	/// <remarks>
	/// The views that show a file of the binding still hold the old providers, so the caller rebinds them (<c>DocumentSession.RebindViews</c>).
	/// </remarks>
	public async ValueTask RecreateFeaturesAsync()
	{
		ObjectDisposedException.ThrowIf(_isDisposed, this);

		if (_isRecreating || _features is not { } old)
			return;

		_isRecreating = true;

		try
		{
			FeaturesDisposing?.Invoke(this, EventArgs.Empty);

			_features = null;

			try
			{
				await old.DisposeAsync().ConfigureAwait(true);
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				_context.Logger.LogWarning(exception, "The features of the binding {Binding} did not dispose cleanly.", Key);
			}
		}
		finally
		{
			_isRecreating = false;
		}

		// The binding was disposed while the old backends stopped: nothing starts again.
		if (!_isDisposed)
			_ = GetFeatures();
	}

	/// <summary>
	/// Disposes the feature set when it was created.
	/// </summary>
	/// <returns>A task that completes when the backends of the feature set are released.</returns>
	public async ValueTask DisposeAsync()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		if (_features is null)
			return;

		FeaturesDisposing?.Invoke(this, EventArgs.Empty);

		try
		{
			await _features.DisposeAsync().ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_context.Logger.LogWarning(exception, "The features of the binding {Binding} did not dispose cleanly.", Key);
		}
		finally
		{
			_features = null;
		}
	}
}

/// <summary>
/// The feature set that callers see while the real one is recreated: no providers, nothing to dispose.
/// </summary>
file sealed class EmptyFeatureSet : ILanguageFeatureSet
{
	public static EmptyFeatureSet Instance { get; } = new();

	public LanguageFeatures Features => LanguageFeatures.None;

	public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
