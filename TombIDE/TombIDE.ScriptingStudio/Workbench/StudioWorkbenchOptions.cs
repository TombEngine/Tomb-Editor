using System.IO;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// The files of the workbench that live next to the settings of the user, in the configs folder.
/// </summary>
/// <param name="KeyBindingsFile">The file that holds the key binding overrides of the user.</param>
/// <param name="LayoutsFile">The file that holds the named layouts of the user.</param>
public sealed record StudioWorkbenchOptions(string KeyBindingsFile, string LayoutsFile)
{
	/// <summary>The name of the key binding overrides file.</summary>
	public const string KeyBindingsFileName = "ScriptingStudioKeyBindings.json";

	/// <summary>The name of the named layouts file.</summary>
	public const string LayoutsFileName = "ScriptingStudioLayouts.json";

	/// <summary>Gets the options for the configs folder of the application.</summary>
	public static StudioWorkbenchOptions Default { get; } = new(
		Path.Combine(DefaultPaths.ConfigsDirectory, KeyBindingsFileName),
		Path.Combine(DefaultPaths.ConfigsDirectory, LayoutsFileName));
}
