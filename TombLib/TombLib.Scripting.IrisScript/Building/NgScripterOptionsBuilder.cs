using IrisScript;
using System.IO;
using TombLib.Scripting.Languages;
using NgDialect = IrisScript.IrisScriptDialect;

namespace TombLib.Scripting.IrisScript.Building;

/// <summary>
/// Maps a workspace to the options of the IrisScript compiler.
/// </summary>
/// <remarks>
/// The options start from <see cref="IrisScriptCompilerOptions.CreateDefaults(NgDialect, string, string?, MainLanguageSelector?)"/>, so the folder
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
	/// <param name="options">The options of the IrisScript binding, or <see langword="null"/> for the defaults.</param>
	/// <returns>
	/// The engine folder, the script folder of the IrisScript binding, the plugin folder (the workspace's, else the compiler's
	/// default), the constants file and the main language.
	/// </returns>
	public static IrisScriptCompilerOptions Create(ScriptWorkspace workspace, IrisScriptOptions? options = null)
		=> Create(workspace.EngineFolder, workspace.GetBindingRoot(IrisScriptIds.Language), workspace.PluginsFolder, workspace.Resources.ProgramDirectory, options);

	/// <summary>
	/// Creates the compiler options for one language binding.
	/// </summary>
	/// <param name="binding">What the binding sees: the folders, the binding root and the resource locator.</param>
	/// <param name="options">The options of the IrisScript binding, or <see langword="null"/> for the defaults.</param>
	/// <returns>The options; the script folder is the root of the binding.</returns>
	public static IrisScriptCompilerOptions Create(LanguageBindingContext binding, IrisScriptOptions? options = null)
		=> Create(binding.EngineFolder, binding.BindingRoot, binding.PluginsFolder, binding.Resources.ProgramDirectory, options);

	/// <summary>
	/// Creates the compiler options from the folders of a project.
	/// </summary>
	/// <param name="engineFolder">The engine folder that the compiler publishes to.</param>
	/// <param name="scriptFolder">The folder that holds <c>Script.txt</c>.</param>
	/// <param name="pluginsFolder">The plugin folder, or <see langword="null"/> for the compiler default.</param>
	/// <param name="programDirectory">The program folder, where the constants file ships.</param>
	/// <param name="options">The options of the IrisScript binding, or <see langword="null"/> for the defaults.</param>
	/// <returns>The compiler options.</returns>
	public static IrisScriptCompilerOptions Create(string engineFolder, string scriptFolder, string? pluginsFolder, string programDirectory, IrisScriptOptions? options = null)
	{
		options ??= new IrisScriptOptions();

		NgDialect dialect = options.Dialect == IrisScriptDialect.Tr4 ? NgDialect.Tr4 : NgDialect.Trng;

		// A classic dialect publishes every language and takes no main language, no constants file and no plugin folder.
		if (!IrisScriptCompilerOptions.HasNgLayer(dialect))
			return CreateDefaults(dialect, engineFolder, scriptFolder, mainLanguage: null);

		MainLanguageSelector? mainLanguage = MainLanguageSelector.FromText(options.MainLanguage ?? GetDefaultMainLanguage(scriptFolder));

		IrisScriptCompilerOptions defaults = CreateDefaults(dialect, engineFolder, scriptFolder, mainLanguage);

		return defaults with
		{
			PluginDirectory = pluginsFolder ?? defaults.PluginDirectory,

			// A project without an Objects.h of its own is read with the stock one; a file in the engine folder wins, and nothing is copied into the project.
			DefaultObjectsHeaderPath = ObjectsHeader.GetDefaultPath(programDirectory),
			ConstantsFilePath = GetConstantsFilePath(programDirectory, options)
		};
	}

	// The compiler rejects a blank engine folder, which a workspace without a game folder has; its options then hold the folders as they are.
	private static IrisScriptCompilerOptions CreateDefaults(NgDialect dialect, string engineFolder, string scriptFolder, MainLanguageSelector? mainLanguage)
		=> string.IsNullOrWhiteSpace(engineFolder)
			? new IrisScriptCompilerOptions { Dialect = dialect, EngineDirectory = engineFolder, ScriptDirectory = scriptFolder, MainLanguage = mainLanguage }
			: IrisScriptCompilerOptions.CreateDefaults(dialect, engineFolder, scriptFolder, mainLanguage);

	// A standard project lists English first; without a selector the compiler warns on every run that it picked the first language.
	private static string? GetDefaultMainLanguage(string scriptFolder)
		=> File.Exists(Path.Combine(scriptFolder, DefaultMainLanguage + ".txt")) ? DefaultMainLanguage : null;

	private static string GetConstantsFilePath(string programDirectory, IrisScriptOptions options)
	{
		string file = string.IsNullOrWhiteSpace(options.ConstantsFile) ? ConstantsFileName : options.ConstantsFile;

		return Path.IsPathRooted(file) ? file : Path.Combine(programDirectory, file);
	}
}
