using System;
using System.IO;
using TombLib.Scripting.ClassicScript.Cleaning;
using TombLib.Scripting.IO;

namespace TombLib.Scripting.ClassicScript.Compilers;

/// <summary>
/// Shared per-file copy behavior for Classic Script compilers that reformats
/// <c>.txt</c> files before writing them to the staging directory.
/// </summary>
/// <remarks>
/// Each <c>.txt</c> is decoded with its detected encoding (a byte-order mark decides; otherwise strict UTF-8, then Windows-1252) and
/// written as Windows-1252, which the game requires. A character that Windows-1252 lacks fails with the file, the line and the
/// position (<see cref="ScriptEncodingException"/>) and never becomes <c>?</c>.
/// </remarks>
internal static class CompilerFileCopy
{
	public static void CopyTextFormatted(string sourceFilePath, string targetFilePath)
	{
		if (sourceFilePath.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
		{
			string fileContent = ScriptTextFile.Read(sourceFilePath);

			// The original text is checked first, so the position of a bad character names the file as the user sees it.
			ScriptTextFile.EncodeWindows1252(fileContent, sourceFilePath);

			fileContent = ClassicScriptDocumentFormatter.FormatCompilerOutput(fileContent);
			File.WriteAllBytes(targetFilePath, ScriptTextFile.EncodeWindows1252(fileContent, sourceFilePath));
		}
		else
		{
			File.Copy(sourceFilePath, targetFilePath);
		}
	}
}
