using System;
using System.IO;

namespace TombIDE.Core.Engines;

/// <summary>
/// Finds the executable of an engine in an engine folder.
/// </summary>
public static class EngineExecutables
{
	/// <summary>
	/// Finds the executable of a known engine.
	/// </summary>
	/// <param name="engine">The engine.</param>
	/// <param name="engineRoot">The engine folder of the project.</param>
	/// <returns>
	/// The path of the executable, the first of the engine's names that exists, or <see langword="null"/> when there is none. An engine with platform folders keeps its
	/// executable in the one that matches the operating system (<c>x64</c> when it exists on a 64-bit system, otherwise <c>x86</c>) as soon as one of them exists.
	/// </returns>
	public static string? Find(EngineDefinition engine, string engineRoot)
	{
		string folder = engineRoot;

		if (engine.Executables.Platform is { } platform)
		{
			string x64 = Path.GetFullPath(Path.Combine(engineRoot, platform.X64));
			string x86 = Path.GetFullPath(Path.Combine(engineRoot, platform.X86));

			if (Directory.Exists(x64) || Directory.Exists(x86))
				folder = Environment.Is64BitOperatingSystem && Directory.Exists(x64) ? x64 : x86;
		}

		foreach (string name in engine.Executables.Names)
		{
			string path = Path.Combine(folder, name);

			if (File.Exists(path))
				return path;
		}

		return null;
	}
}
