using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextFiles;
using TombLib.Scripting;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.Profiles;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Picks the format of a new file (plan T47a, owner decision 2026-11-22): a file that the engine profile gives to the IrisScript or the GameFlow
/// language (TR4, TRNG, TR2, TR3) is Windows-1252, no byte-order mark, CRLF, because the compilers and the games read nothing else; any other file is
/// UTF-8, no byte-order mark, CRLF.
/// </summary>
/// <remarks>
/// A file that already exists keeps the format it was detected in: this applies only to a document that has no file yet.
/// </remarks>
internal sealed class NewFileFormatPolicy
{
	private readonly ScriptEngineProfileMatcher _matcher;

	/// <summary>
	/// Initializes a new instance of the <see cref="NewFileFormatPolicy"/> class.
	/// </summary>
	/// <param name="workspace">The workspace, whose engine profile says which language owns a file.</param>
	/// <param name="identityPolicy">The identity policy, which gives the case rule of the paths.</param>
	public NewFileFormatPolicy(ScriptWorkspace workspace, DocumentIdentityPolicy identityPolicy)
		=> _matcher = new ScriptEngineProfileMatcher(workspace.Profile, workspace.ScriptFolder, identityPolicy.DefaultPathComparison);

	/// <summary>
	/// Tells whether the engine profile gives a file to the IrisScript or the GameFlow language, which the games and their compilers read as Windows-1252.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns><see langword="true"/> for a script file of the game.</returns>
	public bool IsGameScript(string path)
		=> _matcher.FindBinding(path) is { } binding && (binding.Language == IrisScriptIds.Language || binding.Language == GameFlowIds.Language);

	/// <summary>
	/// Gets the format of a new file.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns>The format.</returns>
	public TextFileFormat For(string path)
		=> IsGameScript(path) ? DocumentFormats.NewGameScript : DocumentFormats.NewText;
}
