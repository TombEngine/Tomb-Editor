using System;
using System.IO;

namespace TombLib.Scripting.Resources;

/// <summary>
/// Locates content files in the current folder layout: <c>Resources</c>, <c>Configs</c> and <c>TIDE</c> directly
/// below the application root, so content files do not move.
/// </summary>
public sealed class ScriptResourceLocator : IScriptResourceLocator
{
	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptResourceLocator"/> class.
	/// </summary>
	/// <param name="programDirectory">The application root folder.</param>
	public ScriptResourceLocator(string programDirectory)
		=> ProgramDirectory = programDirectory;

	/// <inheritdoc/>
	public string ProgramDirectory { get; }

	/// <inheritdoc/>
	public string GetPath(ScriptResourceArea area, params string[] relativeSegments)
	{
		string[] segments = new string[relativeSegments.Length + 2];

		segments[0] = ProgramDirectory;
		segments[1] = GetFolderName(area);

		Array.Copy(relativeSegments, 0, segments, 2, relativeSegments.Length);

		return Path.Combine(segments);
	}

	private static string GetFolderName(ScriptResourceArea area) => area switch
	{
		ScriptResourceArea.Resources => "Resources",
		ScriptResourceArea.Configs => "Configs",
		ScriptResourceArea.Tools => "TIDE",
		_ => throw new ArgumentOutOfRangeException(nameof(area), area, "Unknown content area.")
	};
}
