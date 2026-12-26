using System.IO;

namespace TombIDE.Core;

/// <summary>
/// Where the IDE keeps the files that a new project is made of. The services take the folders as input, so that the tests give them folders of their own.
/// </summary>
/// <param name="TemplatesDirectory">The templates folder (<c>TIDE/Templates</c>): the engine packages (<c>Presets</c>), the shared archives, the launcher and the icons.</param>
/// <param name="AssetsDirectory">The <c>Assets</c> folder of the IDE: the wads and textures that a new Tomb Engine project starts with.</param>
/// <param name="TenApiDirectory">The folder with the description of the Tomb Engine API (<c>API.xml</c>) and the <c>.luarc.json</c> (<c>TIDE/TEN</c>).</param>
public sealed record IdeResources(string TemplatesDirectory, string AssetsDirectory, string TenApiDirectory)
{
	/// <summary>The folder of the engine packages that ship with the IDE.</summary>
	public string PresetsDirectory => Path.Combine(TemplatesDirectory, "Presets");

	/// <summary>The launcher that every new project gets.</summary>
	public string LauncherFile => Path.Combine(TemplatesDirectory, "Shared", "PLAY.exe");

	/// <summary>The settings file of the splash screen of the launcher.</summary>
	public string SplashSettingsFile => Path.Combine(TemplatesDirectory, "Shared", "splash.xml");

	/// <summary>
	/// The resources of an installed IDE.
	/// </summary>
	/// <param name="programDirectory">The folder of the IDE.</param>
	/// <returns>The resources below it.</returns>
	public static IdeResources FromProgramDirectory(string programDirectory) => new(
		Path.Combine(programDirectory, "TIDE", "Templates"),
		Path.Combine(programDirectory, "Assets"),
		Path.Combine(programDirectory, "TIDE", "TEN"));
}
