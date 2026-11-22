using System.IO;
using System.Linq;
using TombLib.Scripting.Languages;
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
		=> Create(workspace.EngineFolder, GetScriptFolder(workspace), workspace.PluginsFolder, workspace.Resources.ProgramDirectory, options);

	/// <summary>
	/// Creates the compiler options for one language binding.
	/// </summary>
	/// <param name="binding">What the binding sees: the folders, the binding root and the resource locator.</param>
	/// <param name="options">The options of the ClassicScript binding, or <see langword="null"/> for the defaults.</param>
	/// <returns>The options; the script folder is the root of the binding.</returns>
	public static TRNGCompilerOptions Create(LanguageBindingContext binding, ClassicScriptOptions? options = null)
		=> Create(binding.EngineFolder, binding.BindingRoot, binding.PluginsFolder, binding.Resources.ProgramDirectory, options);

	/// <summary>
	/// Creates the compiler options from the folders of a project.
	/// </summary>
	/// <param name="engineFolder">The engine folder that the compiler publishes to.</param>
	/// <param name="scriptFolder">The folder that holds <c>Script.txt</c>.</param>
	/// <param name="pluginsFolder">The plugin folder, or <see langword="null"/> for the compiler default.</param>
	/// <param name="programDirectory">The program folder, where the constants file ships.</param>
	/// <param name="options">The options of the ClassicScript binding, or <see langword="null"/> for the defaults.</param>
	/// <returns>The compiler options.</returns>
	public static TRNGCompilerOptions Create(string engineFolder, string scriptFolder, string? pluginsFolder, string programDirectory, ClassicScriptOptions? options = null)
	{
		options ??= new ClassicScriptOptions();

		MainLanguageSelector? mainLanguage = MainLanguageSelector.FromText(options.MainLanguage ?? GetDefaultMainLanguage(scriptFolder));

		TRNGCompilerOptions defaults = TRNGCompilerOptions.CreateDefaults(engineFolder, mainLanguage);

		return defaults with
		{
			ScriptDirectory = scriptFolder,
			PluginDirectory = pluginsFolder ?? defaults.PluginDirectory,
			ConstantsFilePath = GetConstantsFilePath(programDirectory, options)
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

	private static string GetConstantsFilePath(string programDirectory, ClassicScriptOptions options)
	{
		string file = string.IsNullOrWhiteSpace(options.ConstantsFile) ? ConstantsFileName : options.ConstantsFile;

		return Path.IsPathRooted(file) ? file : Path.Combine(programDirectory, file);
	}
}
