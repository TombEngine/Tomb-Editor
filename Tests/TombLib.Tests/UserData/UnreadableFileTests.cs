using TombLib.Utils;

namespace TombLib.Tests.UserData;

[TestClass]
public sealed class UnreadableFileTests
{
	[TestMethod]
	public void AFileMovesAside_AndNeverTakesTheNameOfAnOlderOne()
	{
		string folder = Directory.CreateTempSubdirectory("UnreadableFile").FullName;
		string path = Path.Combine(folder, "Presets.xml");

		try
		{
			for (int i = 0; i < 3; i++)
			{
				File.WriteAllText(path, i.ToString());
				Assert.AreEqual(i.ToString(), File.ReadAllText(UnreadableFile.SetAside(path)));
			}

			Assert.IsFalse(File.Exists(path));
			CollectionAssert.AreEquivalent(new[] { "0", "1", "2" }, Directory.GetFiles(folder, "Presets.xml.corrupt-*").Select(File.ReadAllText).ToArray());
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}
}
