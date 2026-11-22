using System;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.GameFlowScript;

internal static class GameFlowResourcePaths
{
	private const string ResourceFolderName = "GameFlow";

	private static readonly ScriptResourceLocator s_defaultLocator = new(AppContext.BaseDirectory);

	public static string GetResourcePath(params string[] relativeSegments)
	{
		string[] segments = new string[relativeSegments.Length + 1];

		segments[0] = ResourceFolderName;
		Array.Copy(relativeSegments, 0, segments, 1, relativeSegments.Length);

		return s_defaultLocator.GetPath(ScriptResourceArea.Resources, segments);
	}
}
