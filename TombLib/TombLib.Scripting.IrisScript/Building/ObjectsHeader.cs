using System.IO;

namespace TombLib.Scripting.IrisScript.Building;

/// <summary>
/// Locates the stock <c>Objects.h</c> that a TRNG project is analyzed and compiled with when its engine folder has none.
/// </summary>
/// <remarks>
/// <para>
/// The stock TRNG preset has no <c>Objects.h</c> in its <c>Engine</c> folder, because earlier TombIDE releases compiled with NG Center, whose own game folder
/// (<c>TIDE\NGC\VGE</c>, the virtual game engine that TombIDE writes into <c>center_settings.bin</c>) holds the stock file. The compiler takes the path of a default header in its
/// options (<c>DefaultObjectsHeaderPath</c>) and reads it when the engine folder has no file of its own; a file of the project always wins, as a plugin may extend it. The
/// header is only named, never copied: nothing is written into a project to make it analyze.
/// </para>
/// </remarks>
public static class ObjectsHeader
{
	/// <summary>
	/// The file name of the header.
	/// </summary>
	public const string FileName = "Objects.h";

	/// <summary>
	/// Gets the full path of the stock header that ships with the program.
	/// </summary>
	/// <param name="programDirectory">The program folder.</param>
	/// <returns>The path, which may not exist in a program folder without the NG Center files.</returns>
	public static string GetStockPath(string programDirectory)
		=> Path.GetFullPath(Path.Combine(programDirectory, "TIDE", "NGC", "VGE", FileName));

	/// <summary>
	/// Gets the path to give the compiler as its default header.
	/// </summary>
	/// <param name="programDirectory">The program folder.</param>
	/// <returns>The full path of the stock header, or <see langword="null"/> when the program folder has none (the compiler then reports the missing header as it did before).</returns>
	public static string? GetDefaultPath(string programDirectory)
		=> !string.IsNullOrWhiteSpace(programDirectory) && GetStockPath(programDirectory) is { } stock && File.Exists(stock) ? stock : null;
}
