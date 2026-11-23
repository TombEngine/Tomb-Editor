using System.Collections.Generic;
using TombLib.Scripting.IrisScript.ReferenceData;

namespace TombLib.Scripting.IrisScript.Syntaxes;

/// <summary>
/// Serves the command syntax definitions of IrisScript from the reference data of IrisScript as read-only lookups.
/// </summary>
public sealed class IrisScriptSyntaxCatalogService
{
	private readonly IrisScriptReferenceSource _source;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptSyntaxCatalogService"/> class over the default reference source.
	/// </summary>
	public IrisScriptSyntaxCatalogService()
		: this(IrisScriptReferenceSource.Default)
	{ }

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptSyntaxCatalogService"/> class.
	/// </summary>
	/// <param name="source">The reference source of the binding.</param>
	public IrisScriptSyntaxCatalogService(IrisScriptReferenceSource source)
		=> _source = source;

	private IrisScriptCommandSnapshot Snapshot => IrisScriptCommandSnapshot.For(_source.Reference);

	/// <summary>
	/// Gets all command syntax definitions, old commands first, then new commands.
	/// </summary>
	public IReadOnlyList<IrisScriptSyntaxDefinition> GetCommandSyntaxDefinitions() => Snapshot.Definitions;

	/// <summary>
	/// Gets the syntax definition for the given command key, or null when the key is unknown.
	/// </summary>
	public IrisScriptSyntaxDefinition? GetCommandDefinition(string key)
		=> GetDefinition(Snapshot.DefinitionsByKey, key);

	/// <summary>
	/// Gets the syntax text for the given command key, or null when the key is unknown.
	/// </summary>
	public string? GetCommandSyntax(string key)
		=> GetCommandDefinition(key)?.SyntaxText;

	/// <summary>
	/// Gets the syntax text for the given Customize command key, or null when the key is unknown.
	/// </summary>
	public string? GetCustomizeSyntax(string key)
		=> GetDefinition(Snapshot.CustomizeByKey, key)?.SyntaxText;

	/// <summary>
	/// Gets the syntax text for the given Parameters command key, or null when the key is unknown.
	/// </summary>
	public string? GetParameterSyntax(string key)
		=> GetDefinition(Snapshot.ParametersByKey, key)?.SyntaxText;

	private static IrisScriptSyntaxDefinition? GetDefinition(IReadOnlyDictionary<string, IrisScriptSyntaxDefinition> definitions, string key)
	{
		if (string.IsNullOrWhiteSpace(key))
			return null;

		return definitions.TryGetValue(key, out IrisScriptSyntaxDefinition? definition) ? definition : null;
	}
}
