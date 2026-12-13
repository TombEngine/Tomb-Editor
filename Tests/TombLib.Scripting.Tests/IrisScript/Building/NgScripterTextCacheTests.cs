using Nickelony.CodeKit.Text;
using TombLib.Scripting.IrisScript.Building;
using TombLib.Scripting.IO;

namespace TombLib.Scripting.Tests.IrisScript.Building;

[TestClass]
public class NgScripterTextCacheTests
{
	private static string CreateFile(string text)
	{
		string path = Path.Combine(Path.GetTempPath(), "NgScripterTextCacheTests-" + Path.GetRandomFileName() + ".txt");

		File.WriteAllText(path, text, ScriptEncodings.Windows1252);

		return path;
	}

	private static string TextOf(NgScripterText text)
		=> TextOf(text.Editor);

	private static string TextOf(ITextSnapshot snapshot)
		=> string.Concat(snapshot.Lines.Select(line => snapshot.GetText(line.Offset, line.Length)));

	[TestMethod]
	public async Task GetAsync_ReadsAFileAsWindows1252_AndTheBufferBeatsTheFile()
	{
		string path = CreateFile("caf\u00e9");

		try
		{
			var cache = new NgScripterTextCache(new Dictionary<string, string> { ["C:\\open\\buffer.txt"] = "unsaved" });

			Assert.AreEqual("caf\u00e9", TextOf((await cache.GetAsync(path, CancellationToken.None))!));
			Assert.AreSame(await cache.GetAsync(path, CancellationToken.None), cache.Get(path));
			Assert.AreEqual("unsaved", TextOf((await cache.GetAsync("C:\\open\\buffer.txt", CancellationToken.None))!));
			Assert.AreEqual("unsaved", TextOf(cache.Get("C:\\open\\buffer.txt")!));
		}
		finally
		{
			File.Delete(path);
		}
	}

	[TestMethod]
	public async Task GetAsync_NoPathOrAMissingFile_HasNoText()
	{
		var cache = new NgScripterTextCache();

		Assert.IsNull(await cache.GetAsync(null, CancellationToken.None));
		Assert.IsNull(await cache.GetAsync(Path.Combine(Path.GetTempPath(), "NgScripterTextCacheTests-missing", "x.txt"), CancellationToken.None));
	}

	[TestMethod]
	public async Task GetAsync_ACanceledToken_StopsTheRead()
	{
		string path = CreateFile("text");
		using var cancellation = new CancellationTokenSource();

		await cancellation.CancelAsync();

		try
		{
			await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => new NgScripterTextCache().GetAsync(path, cancellation.Token));
		}
		finally
		{
			File.Delete(path);
		}
	}
}
