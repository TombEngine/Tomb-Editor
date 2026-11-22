namespace TombLib.Scripting.Resources;

/// <summary>
/// Names a content file by its area and its path below the area folder.
/// </summary>
/// <param name="Area">The content area that holds the file.</param>
/// <param name="RelativePath">The path of the file below the area folder, written with slashes.</param>
public sealed record ScriptResourceFile(ScriptResourceArea Area, string RelativePath)
{
	/// <summary>
	/// Gets the full path of the file.
	/// </summary>
	/// <param name="locator">The locator of the content folders.</param>
	/// <returns>The full path; the file is not required to exist.</returns>
	public string Resolve(IScriptResourceLocator locator)
		=> locator.GetPath(Area, RelativePath.Split('/'));
}
