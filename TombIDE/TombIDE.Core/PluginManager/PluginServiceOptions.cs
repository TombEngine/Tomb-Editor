using System.IO;

namespace TombIDE.Core.PluginManager;

/// <summary>
/// The folders of the IDE that the plugin services use. The service takes them as input, so that the tests give it folders of their own.
/// </summary>
/// <param name="MnemonicsDirectory">
/// The folder of NG Center (<c>TIDE/NGC</c>), where it finds the <c>plugin_*.script</c> files when it builds; the script files of the plugins are copied into it, as the legacy deploy did. The folder is
/// shared by every project of the IDE, so with several projects open the last deploy wins here; the Scripting Studio stages the plugin scripts of its own project before every NG Center build (and the
/// studio reads the mnemonics of a project from its plugins folder), so no build and no editor depends on what is left in it.
/// </param>
/// <param name="BundledPluginsDirectory">The folder with the plugins that older versions of the IDE kept inside it, one folder for each plugin (<c>TIDE/TRNG Plugins</c>).</param>
public sealed record PluginServiceOptions(string MnemonicsDirectory, string BundledPluginsDirectory)
{
	/// <summary>
	/// The options of an installed IDE.
	/// </summary>
	/// <param name="programDirectory">The folder of the IDE.</param>
	/// <returns>The options.</returns>
	public static PluginServiceOptions FromProgramDirectory(string programDirectory)
		=> new(Path.Combine(programDirectory, "TIDE", "NGC"), Path.Combine(programDirectory, "TIDE", "TRNG Plugins"));
}
