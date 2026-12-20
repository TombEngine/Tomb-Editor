using TombIDE.Core.Launching;

namespace TombIDE.Core.Tests.Launching;

/// <summary>
/// The log that Open Log opens: the text log that the game wrote last, never a crash dump or a list that the engine writes next to it.
/// </summary>
[TestClass]
public class GameLogChoiceTests
{
	private static readonly DateTime s_crash = new(2026, 3, 2, 10, 0, 0, DateTimeKind.Utc);

	[TestMethod]
	public void ACrashDumpWrittenAfterItsTextReportIsPassedOver()
	{
		GameLogFile[] logs =
		[
			new(@"C:\Game\Engine\Last_Crash_1.mem", 4096, s_crash.AddSeconds(1)),
			new(@"C:\Game\Engine\db_patches_crash.bin", 512, s_crash.AddSeconds(1)),
			new(@"C:\Game\Engine\Last_Crash_1.TXT", 300, s_crash),
			new(@"C:\Game\Engine\LastExtraction.lst", 80, s_crash),
			new(@"C:\Game\Engine\logs\older.log", 100, s_crash.AddHours(-1))
		];

		Assert.AreEqual(logs[2], GameLogChoice.FindNewestText(logs), "The report of the crash is the newest log that a text editor shows; the case of its extension does not matter.");
	}

	[TestMethod]
	public void AnEngineFolderWithOnlyDumpsHasNoLogToOpen()
	{
		GameLogFile[] logs =
		[
			new(@"C:\Game\Engine\Last_Crash_1.mem", 4096, s_crash),
			new(@"C:\Game\Engine\LastExtraction.lst", 80, s_crash)
		];

		Assert.IsNull(GameLogChoice.FindNewestText(logs));
	}
}
