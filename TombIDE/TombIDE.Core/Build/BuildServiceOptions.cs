using System.IO;

namespace TombIDE.Core.Build;

/// <summary>
/// Where the build finds its program and puts its batch list. The service takes the paths as input, so that the tests give it paths of their own.
/// </summary>
/// <param name="TombEditorPath">The path of <c>TombEditor.exe</c>.</param>
/// <param name="TemporaryDirectory">The folder that receives the batch list files. Each build writes one with a name of its own, so that two builds never share a file.</param>
public sealed record BuildServiceOptions(string TombEditorPath, string TemporaryDirectory)
{
	/// <summary>
	/// The options of an installed IDE: Tomb Editor lives in the folder of the IDE.
	/// </summary>
	/// <param name="programDirectory">The folder of the IDE.</param>
	/// <returns>The options, with the temporary folder of the user.</returns>
	public static BuildServiceOptions FromProgramDirectory(string programDirectory)
		=> new(Path.Combine(programDirectory, "TombEditor.exe"), Path.GetTempPath());
}
