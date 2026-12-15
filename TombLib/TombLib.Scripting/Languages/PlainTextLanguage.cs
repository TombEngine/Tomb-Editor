using System.Collections.Generic;
using System.Text.Json;

namespace TombLib.Scripting.Languages;

/// <summary>
/// The language of a file that no other language claims: text with no grammar, no language configuration and no features.
/// </summary>
/// <remarks>
/// The editor host builds its view for any <see cref="IScriptLanguage"/>, so the studio opens an unmatched file with this one
/// (the file opens as plain text, section 2.2 of the redesign plan) instead of inventing a language whose asset files are missing.
/// An editor of plain text logs no warning, probes no file and never hides its text while it waits for a tokenizer.
/// </remarks>
public sealed class PlainTextLanguage : IScriptLanguage
{
	private PlainTextLanguage() { }

	/// <summary>
	/// Gets the one instance; the language has no state.
	/// </summary>
	public static PlainTextLanguage Instance { get; } = new();

	/// <summary>
	/// Gets the identifier of the language.
	/// </summary>
	public static ScriptLanguageId LanguageId { get; } = new("plainText");

	/// <inheritdoc/>
	public ScriptLanguageId Id => LanguageId;

	/// <inheritdoc/>
	public string DisplayName => "Plain text";

	/// <inheritdoc/>
	public ScriptLanguageAssets Assets => ScriptLanguageAssets.None;

	/// <inheritdoc/>
	public IReadOnlyList<CustomEditorContribution> CustomEditors { get; } = [];

	/// <inheritdoc/>
	public ScriptLanguageOptionsResult ParseOptions(JsonElement? options)
	{
		if (options is null)
			return ScriptLanguageOptionsResult.Success(new PlainTextOptions());

		if (options.Value.ValueKind != JsonValueKind.Object)
			return ScriptLanguageOptionsResult.Failure([new("(root)", "The options must be an object.")]);

		List<ScriptLanguageOptionsIssue> issues = [];

		foreach (JsonProperty property in options.Value.EnumerateObject())
			issues.Add(new(property.Name, "Plain text has no options."));

		return issues.Count == 0 ? ScriptLanguageOptionsResult.Success(new PlainTextOptions()) : ScriptLanguageOptionsResult.Failure(issues);
	}

	/// <inheritdoc/>
	public ILanguageFeatureSet CreateFeatures(LanguageBindingContext binding)
		=> new LanguageFeatureSet(LanguageFeatures.None);

	/// <summary>
	/// The options of plain text, of which there are none.
	/// </summary>
	public sealed record PlainTextOptions;
}
