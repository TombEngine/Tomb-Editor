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
	[DataRow("   ", "empty path")]
	[DataRow("Engine/bad\0name", "no path can hold")]
	[DataRow("CON", "reserves for a device")]
	[DataRow("Engine/aux.txt", "reserves for a device")]
	public void AnEntryThatNamesNoUsablePathIsInvalidData(string entryName, string reasonInTheMessage)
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

		InvalidDataException failure = Assert.ThrowsException<InvalidDataException>(() => UpdateWorkset.Create(root, [], [], archive.Entries, []));

		// The message tells why the library refused the entry, so a refusal of another kind (containment) does not pass.
		StringAssert.Contains(failure.Message, reasonInTheMessage, StringComparison.OrdinalIgnoreCase);
	}
}
