using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextFiles;
using TombLib.Scripting;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.Profiles;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Picks the format of a new file (plan T47a, owner decision 2026-11-22): a file that the engine profile gives to the ClassicScript or the GameFlow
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
	/// <param name="identity">The identity policy, which gives the case rule of the paths.</param>
	public NewFileFormatPolicy(ScriptWorkspace workspace, DocumentIdentityPolicy identity)
		=> _matcher = new ScriptEngineProfileMatcher(workspace.Profile, workspace.ScriptFolder, identity.FileDefault);

	/// <summary>
	/// Gets the format of a new file.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns>The format.</returns>
	public TextFileFormat For(string path)
		=> _matcher.FindBinding(path) is { } binding && (binding.Language == ClassicScriptIds.Language || binding.Language == GameFlowIds.Language)
			? DocumentFormats.NewGameScript
			: DocumentFormats.NewText;
}
