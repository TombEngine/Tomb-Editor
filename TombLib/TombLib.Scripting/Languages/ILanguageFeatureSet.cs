using System;

namespace TombLib.Scripting.Languages;

/// <summary>
/// The features of one language binding and the backends that serve them.
/// </summary>
/// <remarks>
/// A feature set is created per binding (<see cref="IScriptLanguage.CreateFeatures"/>) and owns its backends (a
/// language server provider, an analysis host): it disposes them in <see cref="IAsyncDisposable.DisposeAsync"/>,
/// which the host calls when the workspace closes or the binding is removed. The providers themselves are in
/// <see cref="Features"/>. One answerer per language: either a language server provider or in-process providers,
/// never both.
/// </remarks>
public interface ILanguageFeatureSet : IAsyncDisposable
{
	/// <summary>
	/// Gets the providers of the binding, each present exactly when the language can answer it.
	/// </summary>
	LanguageFeatures Features { get; }
}
