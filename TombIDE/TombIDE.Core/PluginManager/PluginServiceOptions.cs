using System.IO;

namespace TombIDE.Core.PluginManager;

/// <summary>
/// The folders of the IDE that the plugin services use. The service takes them as input, so that the tests give it folders of their own.
/// </summary>
/// <param name="MnemonicsDirectory">The folder that the Scripting Studio reads the plugin mnemonics from (<c>TIDE/NGC</c>); the script files of the plugins are copied into it.</param>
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
