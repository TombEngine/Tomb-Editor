using Nickelony.CodeKit.LanguageFeatures.Editing;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.Integration;

/// <summary>
/// The optional requests of the TRNG engine integration: plugin entries and ExtraNG strings.
/// </summary>
/// <remarks>
/// An <see cref="IEngineScriptIntegration"/> implements this interface when its engine has plugins; the host asks for it by type and answers
/// "not supported" for an engine without it (plan T33, T34). Like the level requests, each member produces a <see cref="WorkspaceEdit"/> over
/// the document snapshots of the workspace, so it works for open and closed files.
/// </remarks>
public interface ITrngScriptIntegration
{
	/// <summary>
	/// Produces the change that adds the entry of an installed plugin to the script.
	/// </summary>
	/// <param name="pluginName">The name of the plugin, without extension.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>The edit to apply.</returns>
	Task<WorkspaceEdit> AddPluginEntryAsync(string pluginName, CancellationToken cancellationToken);

	/// <summary>
	/// Produces the change that appends an ExtraNG string to the main language file, with the next free index.
	/// </summary>
	/// <param name="text">The text of the string.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>The edit to apply.</returns>
	Task<WorkspaceEdit> AddNgStringAsync(string text, CancellationToken cancellationToken);
}
