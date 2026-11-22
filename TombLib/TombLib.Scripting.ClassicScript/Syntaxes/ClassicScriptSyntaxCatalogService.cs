using System.Collections.Generic;
using TombLib.Scripting.ClassicScript.ReferenceData;

namespace TombLib.Scripting.ClassicScript.Syntaxes;

/// <summary>
/// Serves the command syntax definitions of ClassicScript from the reference data of NG_Scripter.NET as read-only lookups.
/// </summary>
public sealed class ClassicScriptSyntaxCatalogService
{
	private readonly ClassicScriptReferenceSource _source;

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptSyntaxCatalogService"/> class over the default reference source.
	/// </summary>
	public ClassicScriptSyntaxCatalogService()
		: this(ClassicScriptReferenceSource.Default)
	{ }

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptSyntaxCatalogService"/> class.
	/// </summary>
	/// <param name="source">The reference source of the binding.</param>
	public ClassicScriptSyntaxCatalogService(ClassicScriptReferenceSource source)
		=> _source = source;

	private ClassicScriptCommandSnapshot Snapshot => ClassicScriptCommandSnapshot.For(_source.Reference);

	/// <summary>
	/// Gets all command syntax definitions, old commands first, then new commands.
	/// </summary>
	public IReadOnlyList<ClassicScriptSyntaxDefinition> GetCommandSyntaxDefinitions() => Snapshot.Definitions;

	/// <summary>
	/// Gets the syntax definition for the given command key, or null when the key is unknown.
	/// </summary>
	public ClassicScriptSyntaxDefinition? GetCommandDefinition(string key)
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

	private static ClassicScriptSyntaxDefinition? GetDefinition(IReadOnlyDictionary<string, ClassicScriptSyntaxDefinition> definitions, string key)
	{
		if (string.IsNullOrWhiteSpace(key))
			return null;

		return definitions.TryGetValue(key, out ClassicScriptSyntaxDefinition? definition) ? definition : null;
	}
}
