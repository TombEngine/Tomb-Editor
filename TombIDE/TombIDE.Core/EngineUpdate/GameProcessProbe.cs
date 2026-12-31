using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace TombIDE.Core.EngineUpdate;

/// <summary>
/// Finds the running programs of a folder with <see cref="Process"/>. A process whose file cannot be read (a program of the system, or one that belongs to another user) is not a program of the
/// folder.
/// </summary>
public sealed class GameProcessProbe : IGameProcessProbe
{
	/// <inheritdoc/>
	public IReadOnlyList<string> FindRunning(string folder)
	{
		string root = FolderPaths.Normalize(folder);
		var names = new List<string>();

		foreach (Process process in Process.GetProcesses())
		{
			try
			{
				string? file = ReadFileName(process);

				if (file is not null && LocalPath.TryNormalize(file, out string normalized) && LocalPath.IsFolderOrDescendant(normalized, root, LocalPathComparisonPolicy.CaseInsensitive))
					names.Add(Path.GetFileName(file));
			}
			finally
			{
				process.Dispose();
			}
		}

		return [.. names.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];
	}

	private static string? ReadFileName(Process process)
	{
		try
		{
			return process.MainModule?.FileName;
		}
		catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException)
		{
			return null;
		}
	}
}
