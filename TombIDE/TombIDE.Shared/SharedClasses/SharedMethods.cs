#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace TombIDE.Shared.SharedClasses
{
	public static class SharedMethods
	{
		/// <summary>
		/// Shows a folder, or the folder of a file, in the file explorer. A path that does not exist opens nothing.
		/// </summary>
		public static void OpenInExplorer(string fileOrDirectoryPath)
		{
			string directoryPath;

			if (Directory.Exists(fileOrDirectoryPath))
				directoryPath = fileOrDirectoryPath;
			else if (File.Exists(fileOrDirectoryPath) && Path.GetDirectoryName(fileOrDirectoryPath) is { } parent)
				directoryPath = parent;
			else
				return;

			var startInfo = new ProcessStartInfo
			{
				FileName = "explorer.exe",
				Arguments = FormatExplorerArguments(directoryPath),
				UseShellExecute = true
			};

			Process.Start(startInfo);
		}

		/// <summary>
		/// Writes the command line that shows a folder in the file explorer. The path is quoted (explorer reads a comma in it as a separator), and a backslash at its end is
		/// trimmed (the root of a drive keeps it, doubled), because a backslash before the closing quote would read as an escaped quote.
		/// </summary>
		/// <param name="directoryPath">The folder.</param>
		/// <returns>The arguments of <c>explorer.exe</c>.</returns>
		public static string FormatExplorerArguments(string directoryPath)
		{
			string path = Path.TrimEndingDirectorySeparator(directoryPath);

			// The root of a drive keeps its backslash, which is doubled before the quote.
			if (path.EndsWith('\\'))
				path += '\\';

			return "\"" + path + "\"";
		}

		public static void CopyFilesRecursively(string sourcePath, string targetPath)
		{
			if (!Directory.Exists(targetPath))
				Directory.CreateDirectory(targetPath);

			// Create directories
			foreach (string dirPath in Directory.GetDirectories(sourcePath, "*", SearchOption.AllDirectories))
				Directory.CreateDirectory(dirPath.Replace(sourcePath, targetPath));

			// Copy files
			foreach (string newPath in Directory.GetFiles(sourcePath, "*.*", SearchOption.AllDirectories))
				File.Copy(newPath, newPath.Replace(sourcePath, targetPath), true);
		}

		public static void DeleteFiles(string[] files)
		{
			foreach (string file in files)
				if (File.Exists(file))
					File.Delete(file);
		}

		public static void DisposeItems(IEnumerable<IDisposable> items)
			=> DisposeItems(items.ToArray());

		public static void DisposeItems(params IDisposable[] items)
		{
			if (items != null)
				for (int i = 0; i < items.Length; i++)
					items[i].Dispose();
		}
	}
}
