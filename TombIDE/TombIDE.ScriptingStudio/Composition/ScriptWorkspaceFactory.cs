using System;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting;
using TombLib.Scripting.Resources;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// Builds the <see cref="ScriptWorkspace"/> of the opened project from what the host gives (plan 2.7, T25). With the profile catalog it is the
/// only code of the studio that names the engine of a project; the host's own adapter is the only code that reads the project model.
/// </summary>
/// <param name="catalog">The engine profile catalog.</param>
/// <param name="resources">The locator of the content files that ship with the application.</param>
internal sealed class ScriptWorkspaceFactory(ScriptEngineProfileCatalog catalog, IScriptResourceLocator resources)
{
	/// <summary>
	/// Creates the workspace of a project.
	/// </summary>
	/// <param name="source">What the host knows about the project.</param>
	/// <returns>The workspace: the folders, the engine profile and the content locator.</returns>
	/// <remarks>
	/// The plugins folder comes from the host, which only gives one for an engine that has plugins (TRNG: the <c>Plugin_*.script</c> files live in
	/// <c>Plugins\&lt;name&gt;\</c>, not in the engine folder). With a null or a wrong folder every plugin constant is unknown to the TRNG compiler
	/// and the editor paints it as an error, so the folder is set here and nowhere else.
	/// </remarks>
	public ScriptWorkspace Create(IScriptingStudioProjectSource source)
	{
		ArgumentNullException.ThrowIfNull(source);

		return new ScriptWorkspace(
			source.ProjectRoot,
			source.ScriptFolder,
			source.EngineFolder,
			catalog.GetProfile(source.ScriptProfileId, source.ProjectRoot),
			resources)
		{
			PluginsFolder = source.PluginsFolder,
			EngineExecutable = source.EngineExecutable,
			EngineVersion = source.EngineVersion,
			MainScriptFile = source.MainScriptFile,
			DefaultLanguageFile = source.DefaultLanguageFile
		};
	}
}
