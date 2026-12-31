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
	/// Marks every entry of a zip file as made on Unix, where a backslash is a character of a name like any other.
	/// </summary>
	public static string MarkAsUnix(string path)
	{
		byte[] bytes = File.ReadAllBytes(path);

		// The list of entries has a record for each: a signature of four bytes, the version, and the system that made the entry.
		for (int i = 0; i + 5 < bytes.Length; i++)
		{
			if (bytes.AsSpan(i, 4).SequenceEqual("PK\u0001\u0002"u8))
				bytes[i + 5] = 3;
		}

		File.WriteAllBytes(path, bytes);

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
