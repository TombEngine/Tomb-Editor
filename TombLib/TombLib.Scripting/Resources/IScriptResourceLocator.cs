namespace TombLib.Scripting.Resources;

/// <summary>
/// Locates the content files that ship next to the application, so no library reads <c>AppContext.BaseDirectory</c> itself.
/// </summary>
public interface IScriptResourceLocator
{
	/// <summary>
	/// Gets the application root folder.
	/// </summary>
	string ProgramDirectory { get; }

	/// <summary>
	/// Gets the full path of a file or folder inside a content area.
	/// </summary>
	/// <param name="area">The content area.</param>
	/// <param name="relativeSegments">The path segments below the area folder.</param>
	/// <returns>The full path; the file or folder is not required to exist.</returns>
	string GetPath(ScriptResourceArea area, params string[] relativeSegments);
}
