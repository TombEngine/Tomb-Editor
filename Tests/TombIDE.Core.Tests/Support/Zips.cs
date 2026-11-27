using System.IO.Compression;
using System.Text;

namespace TombIDE.Core.Tests.Support;

/// <summary>
/// Makes zip files and zip archives in memory for the tests.
/// </summary>
internal static class Zips
{
	/// <summary>
	/// Writes a zip file. An entry name that ends with a slash is a folder; every other entry has <paramref name="content"/> as its text.
	/// </summary>
	public static string Write(string path, string content, params string[] entryNames)
		=> Write(path, [.. entryNames.Select(name => (name, content))]);

	/// <summary>
	/// Writes a zip file from entries with their own text.
	/// </summary>
	public static string Write(string path, IEnumerable<(string Name, string Content)> entries)
	{
		_ = Directory.CreateDirectory(Path.GetDirectoryName(path) ?? string.Empty);

		using FileStream stream = File.Create(path);
		using var archive = new ZipArchive(stream, ZipArchiveMode.Create);

		foreach ((string name, string content) in entries)
		{
			ZipArchiveEntry entry = archive.CreateEntry(name);

			if (name.EndsWith('/'))
				continue;

			using Stream entryStream = entry.Open();
			entryStream.Write(Encoding.UTF8.GetBytes(content));
		}

		return path;
	}

	/// <summary>
	/// Writes a zip file from entries with their own bytes.
	/// </summary>
	public static string WriteBytes(string path, IEnumerable<(string Name, byte[] Content)> entries)
	{
		_ = Directory.CreateDirectory(Path.GetDirectoryName(path) ?? string.Empty);

		using FileStream stream = File.Create(path);
		using var archive = new ZipArchive(stream, ZipArchiveMode.Create);

		foreach ((string name, byte[] content) in entries)
		{
			ZipArchiveEntry entry = archive.CreateEntry(name);

			using Stream entryStream = entry.Open();
			entryStream.Write(content);
		}

		return path;
	}

	/// <summary>
	/// Makes an archive in memory that the test reads from; dispose it when done.
	/// </summary>
	public static ZipArchive InMemory(params string[] entryNames)
	{
		var stream = new MemoryStream();

		using (var writer = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
		{
			foreach (string name in entryNames)
			{
				ZipArchiveEntry entry = writer.CreateEntry(name);

				if (name.EndsWith('/'))
					continue;

				using Stream entryStream = entry.Open();
				entryStream.Write(Encoding.UTF8.GetBytes("content"));
			}
		}

		stream.Position = 0;

		return new ZipArchive(stream, ZipArchiveMode.Read);
	}
}
