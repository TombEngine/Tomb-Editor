using Microsoft.Extensions.Logging;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Languages;

/// <summary>
/// Everything one language binding sees when its feature set is created.
/// </summary>
/// <remarks>
/// The context deliberately has no engine profile and no engine identifier, so a language cannot branch on the engine:
/// engine differences are data in the binding options. Features are created per binding, never per workspace.
/// </remarks>
/// <param name="ProjectRoot">The project root folder.</param>
/// <param name="ScriptFolder">The folder that holds the script files.</param>
/// <param name="EngineFolder">The engine folder.</param>
/// <param name="BindingRoot">The full path of the folder the binding is rooted at.</param>
/// <param name="Binding">The language binding the feature set is created for.</param>
/// <param name="Options">
/// The typed options of the binding as the language parsed them, or <see langword="null"/> when the language has no options.
/// </param>
/// <param name="Documents">The source of document text, open buffers first.</param>
/// <param name="Resources">The locator of the content files that ship with the application.</param>
/// <param name="Logger">The logger of the binding.</param>
public sealed record LanguageBindingContext(
	string ProjectRoot,
	string ScriptFolder,
	string EngineFolder,
	string BindingRoot,
	LanguageBinding Binding,
	object? Options,
	IDocumentSnapshotSource Documents,
	IScriptResourceLocator Resources,
	ILogger Logger)
{
	/// <summary>
	/// Gets the folder that holds the plugin scripts and libraries of the engine, or <see langword="null"/> when there is none.
	/// </summary>
	/// <remarks>
	/// It is not a positional member, so the languages and engines without plugins never name it.
	/// </remarks>
	public string? PluginsFolder { get; init; }

	/// <summary>
	/// Creates the context of one binding of a workspace.
	/// </summary>
	/// <param name="workspace">The workspace; only its folders and resource locator are copied.</param>
	/// <param name="binding">The language binding.</param>
	/// <param name="options">The typed options of the binding.</param>
	/// <param name="documents">The source of document text.</param>
	/// <param name="logger">The logger of the binding.</param>
	/// <returns>The context for <paramref name="binding"/>.</returns>
	public static LanguageBindingContext Create(
		ScriptWorkspace workspace,
		LanguageBinding binding,
		object? options,
		IDocumentSnapshotSource documents,
		ILogger logger)
	{
		return new(
			workspace.ProjectRoot,
			workspace.ScriptFolder,
			workspace.EngineFolder,
			workspace.GetBindingRoot(binding),
			binding,
			options,
			documents,
			workspace.Resources,
			logger)
		{
			PluginsFolder = workspace.PluginsFolder
		};
	}

	/// <summary>
	/// Gets the typed options of the binding as a given type.
	/// </summary>
	/// <typeparam name="TOptions">The options type of the language.</typeparam>
	/// <returns>The options, or <see langword="null"/> when there are none or they have another type.</returns>
	public TOptions? GetOptions<TOptions>()
		where TOptions : class
		=> Options as TOptions;
}
