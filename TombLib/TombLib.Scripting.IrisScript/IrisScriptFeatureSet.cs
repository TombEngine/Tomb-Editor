using System;
using System.Threading.Tasks;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.IrisScript;

/// <summary>
/// The feature set of an IrisScript binding: the providers of <see cref="LanguageFeatures"/>, and the editing services that a host needs to build a
/// command on and that no provider slot covers (the next free index).
/// </summary>
public sealed class IrisScriptFeatureSet : ILanguageFeatureSet
{
	private readonly LanguageFeatureSet _inner;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptFeatureSet"/> class.
	/// </summary>
	/// <param name="features">The providers of the binding.</param>
	/// <param name="indexService">The service that finds the next free index of a command.</param>
	/// <param name="owned">The backends that this feature set disposes with itself, in reverse order.</param>
	public IrisScriptFeatureSet(LanguageFeatures features, IIrisScriptIndexService indexService, params object[] owned)
	{
		_inner = new LanguageFeatureSet(features, owned);
		IndexService = indexService;
	}

	/// <inheritdoc/>
	public LanguageFeatures Features => _inner.Features;

	/// <summary>
	/// Gets the service that finds the next free index of the command at an offset (the "type first available ID" command).
	/// </summary>
	public IIrisScriptIndexService IndexService { get; }

	/// <inheritdoc/>
	public ValueTask DisposeAsync()
		=> _inner.DisposeAsync();
}
