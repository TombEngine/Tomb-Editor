using System;
using System.IO;

namespace TombLib.Scripting.IrisScript.Building;

/// <summary>
/// Finds the <c>Objects.h</c> that a TRNG project is analyzed and compiled with.
/// </summary>
/// <remarks>
/// <para>
/// The IrisScript compiler reads <c>Objects.h</c> from the engine folder of the project and has no option that names another path. The stock TRNG preset has no such file
/// in its <c>Engine</c> folder, because the WinForms TombIDE compiled with NG Center, whose own game folder (<c>TIDE\NGC\VGE</c>, the virtual game engine that TombIDE writes into <c>center_settings.bin</c>) holds the
/// stock <c>Objects.h</c>. So a project without the file is given a copy of that one, and every analysis and build finds it. A file that the project has stays: it
/// is the one of the project (a plugin may extend it).
/// </para>
/// </remarks>
public static class ObjectsHeader
{
	/// <summary>
	/// The file name of the header.
	/// </summary>
	public const string FileName = "Objects.h";

	/// <summary>
	/// Gets the path of the stock header that ships with the program.
	/// </summary>
	/// <param name="programDirectory">The program folder.</param>
	/// <returns>The path, which may not exist in a program folder without the NG Center files.</returns>
	public static string GetStockPath(string programDirectory)
		=> Path.Combine(programDirectory, "TIDE", "NGC", "VGE", FileName);

	/// <summary>
	/// Copies the stock header into an engine folder that has none.
	/// </summary>
	/// <param name="engineFolder">The engine folder of the project.</param>
	/// <param name="programDirectory">The program folder.</param>
	/// <returns><see langword="true"/> when the header was copied; <see langword="false"/> when the project has one, the folder or the stock file is missing, or the copy failed.</returns>
	public static bool EnsureInEngineFolder(string engineFolder, string programDirectory)
	{
		if (string.IsNullOrWhiteSpace(engineFolder) || string.IsNullOrWhiteSpace(programDirectory) || !Directory.Exists(engineFolder))
			return false;

		string target = Path.Combine(engineFolder, FileName);
		string stock = GetStockPath(programDirectory);

		if (File.Exists(target) || !File.Exists(stock))
			return false;

		try
		{
			File.Copy(stock, target, overwrite: false);

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A read-only project folder keeps the analysis as it was: the warning names the missing file.
			return false;
		}
	}
}
