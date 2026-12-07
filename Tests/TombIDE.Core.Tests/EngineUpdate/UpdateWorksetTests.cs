using System.IO.Compression;
using TombIDE.Core.EngineUpdate;

namespace TombIDE.Core.Tests.EngineUpdate;

/// <summary>
/// The work set of an update refuses an entry that names no usable path with an <see cref="InvalidDataException"/> that names the entry, as the library resolver does for a blank name, for a character
/// that a path cannot hold and, on Windows, for a device name (<c>CON</c>, or <c>aux.txt</c> in any folder).
/// </summary>
[TestClass]
public class UpdateWorksetTests
{
	[TestMethod]
	[DataRow("   ")]
	[DataRow("Engine/bad\0name")]
	[DataRow("CON")]
	[DataRow("Engine/aux.txt")]
	public void AnEntryThatNamesNoUsablePathIsInvalidData(string entryName)
	{
		string root = Path.Combine(Path.GetTempPath(), "tide-workset-" + Guid.NewGuid().ToString("N"));

		using var stream = new MemoryStream();

		using (var writer = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
		{
			using Stream entryStream = writer.CreateEntry(entryName).Open();

			entryStream.WriteByte(1);
		}

		stream.Position = 0;

		using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

		_ = Assert.ThrowsException<InvalidDataException>(() => UpdateWorkset.Create(root, [], [], archive.Entries, []));
	}
}
