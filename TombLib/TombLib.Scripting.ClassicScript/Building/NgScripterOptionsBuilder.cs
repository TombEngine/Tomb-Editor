using System.IO;
using System.Linq;
using TombLib.Scripting.Profiles;
using TRNGScriptCompiler;

namespace TombLib.Scripting.ClassicScript.Building;

/// <summary>
/// Maps a workspace to the options of the NG_Scripter.NET compiler.
/// </summary>
/// <remarks>
/// The options start from <see cref="TRNGCompilerOptions.CreateDefaults(string, MainLanguageSelector?)"/>, so the folder
/// conventions of the compiler stay its own; only what the workspace knows better is replaced.
/// </remarks>
public static class NgScripterOptionsBuilder
{
	/// <summary>
	/// The file name of the NG constants file that ships next to the compiler.
	/// </summary>
	public const string ConstantsFileName = "scripter_constants.txt";

	private const string DefaultMainLanguage = "English";

	/// <summary>
	/// Creates the compiler options for a workspace.
	/// </summary>
	/// <param name="workspace">The workspace: engine folder, script folder, plugin folder and program folder.</param>
	/// <param name="options">The options of the ClassicScript binding, or <see langword="null"/> for the defaults.</param>
	/// <returns>
	/// The engine folder, the script folder of the ClassicScript binding, the plugin folder (the workspace's, else the compiler's
	/// default), the constants file and the main language.
	/// </returns>
	public static TRNGCompilerOptions Create(ScriptWorkspace workspace, ClassicScriptOptions? options = null)
	{
		options ??= new ClassicScriptOptions();

		string scriptFolder = GetScriptFolder(workspace);
		MainLanguageSelector? mainLanguage = MainLanguageSelector.FromText(options.MainLanguage ?? GetDefaultMainLanguage(scriptFolder));

		TRNGCompilerOptions defaults = TRNGCompilerOptions.CreateDefaults(workspace.EngineFolder, mainLanguage);

		return defaults with
		{
			ScriptDirectory = scriptFolder,
			PluginDirectory = workspace.PluginsFolder ?? defaults.PluginDirectory,
			ConstantsFilePath = GetConstantsFilePath(workspace, options)
		};
	}

	/// <summary>
	/// Gets the folder of the ClassicScript binding: the script folder combined with the root of the binding.
	/// </summary>
	/// <param name="workspace">The workspace.</param>
	/// <returns>The full path; the script folder when the profile has no ClassicScript binding.</returns>
	internal static string GetScriptFolder(ScriptWorkspace workspace)
	{
		LanguageBinding? binding = workspace.Profile.Languages.FirstOrDefault(candidate => candidate.Language == ClassicScriptIds.Language);

		return binding is null ? workspace.ScriptFolder : workspace.GetBindingRoot(binding);
	}

	// A standard project lists English first; without a selector the compiler warns on every run that it picked the first language.
	private static string? GetDefaultMainLanguage(string scriptFolder)
		=> File.Exists(Path.Combine(scriptFolder, DefaultMainLanguage + ".txt")) ? DefaultMainLanguage : null;

	private static string GetConstantsFilePath(ScriptWorkspace workspace, ClassicScriptOptions options)
	{
		string file = string.IsNullOrWhiteSpace(options.ConstantsFile) ? ConstantsFileName : options.ConstantsFile;

		return Path.IsPathRooted(file) ? file : Path.Combine(workspace.Resources.ProgramDirectory, file);
	}
}
