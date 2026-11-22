using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Building;
using TombLib.Scripting.ClassicScript.ReferenceData;
using TombLib.Scripting.Tests.ClassicScript.Building;
using TRNGScriptCompiler;
using TRNGScriptCompiler.LanguageService;

namespace TombLib.Scripting.Tests.ClassicScript.ReferenceData;

[TestClass]
public class ClassicScriptOpenBuffersTests
{
	private static readonly string s_folder = Path.Combine(Path.GetTempPath(), "OpenBuffersTests");

	private sealed class ListLogger : ILogger
	{
		public List<(LogLevel Level, Exception? Exception)> Entries { get; } = [];

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
			=> null;

		public bool IsEnabled(LogLevel logLevel)
			=> true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
			=> Entries.Add((logLevel, exception));
	}

	private static string PathOf(string name)
		=> Path.Combine(s_folder, name);

	private static DocumentUri Uri(string name)
		=> DocumentUri.FromLocalPath(PathOf(name));

	// The text of a script that includes one file, so the include that the project files find is the text that the overlay holds.
	private static string Script(string includeName)
		=> "#INCLUDE \"" + includeName + "\"\r\n";

	// The overlay has no public reader; the project files read script.txt through it.
	private static string? ReadIncludeOfScript(VirtualFileSystem? overlay)
	{
		TRNGCompilerOptions options = TRNGCompilerOptions.CreateDefaults(s_folder, null) with { ScriptDirectory = s_folder };

		return ClassicScriptProjectFiles.Read(options, overlay).Includes.Select(include => Path.GetFileName(include.TargetPath)).SingleOrDefault();
	}

	[TestMethod]
	public void GetOverlay_NoDocument_IsNull()
		=> Assert.IsNull(new ClassicScriptOpenBuffers().GetOverlay());

	[TestMethod]
	public void GetOverlay_HoldsTheTextOfAnOpenDocument_AndForgetsAClosedOne()
	{
		var buffers = new ClassicScriptOpenBuffers();

		buffers.Set(Uri("Script.txt"), Script("first.txt"), 1);

		VirtualFileSystem? overlay = buffers.GetOverlay();

		Assert.AreEqual("first.txt", ReadIncludeOfScript(overlay));
		Assert.AreSame(overlay, buffers.GetOverlay());

		buffers.Set(Uri("script.txt"), Script("second.txt"), 2);

		Assert.AreEqual("second.txt", ReadIncludeOfScript(buffers.GetOverlay()));

		buffers.Remove(Uri("script.txt"));

		Assert.IsNull(buffers.GetOverlay());
		Assert.AreEqual(0, buffers.GetDocuments().Count);
	}

	[TestMethod]
	public void Set_ANewVersionOfTheSameText_KeepsTheOverlay()
	{
		var buffers = new ClassicScriptOpenBuffers();

		buffers.Set(Uri("a.txt"), "text", 1);

		VirtualFileSystem? overlay = buffers.GetOverlay();

		buffers.Set(Uri("a.txt"), new string("text".ToCharArray()), 2);

		Assert.AreSame(overlay, buffers.GetOverlay());
		Assert.AreEqual(2, buffers.GetDocuments().Single().Version);
	}

	[TestMethod]
	public void GetOverlay_WithANewerText_ReadsThatTextForThatCallOnly()
	{
		var buffers = new ClassicScriptOpenBuffers();

		buffers.Set(Uri("script.txt"), Script("old.txt"), 1);

		Assert.AreEqual("newer.txt", ReadIncludeOfScript(buffers.GetOverlay(PathOf("script.txt"), Script("newer.txt"))));
		Assert.AreEqual("old.txt", ReadIncludeOfScript(buffers.GetOverlay()));
		Assert.AreSame(buffers.GetOverlay(), buffers.GetOverlay(PathOf("script.txt"), Script("old.txt")));

		// A document that is not open yet takes part too.
		Assert.AreEqual("only.txt", ReadIncludeOfScript(new ClassicScriptOpenBuffers().GetOverlay(PathOf("script.txt"), Script("only.txt"))));
	}

	[TestMethod]
	public void IsCurrent_TellsWhetherTheLastReportedTextIsThatText()
	{
		var buffers = new ClassicScriptOpenBuffers();

		buffers.Set(Uri("a.txt"), "text", 1);

		Assert.IsTrue(buffers.IsCurrent(Uri("a.txt"), "text"));
		Assert.IsFalse(buffers.IsCurrent(Uri("a.txt"), "other"));
		Assert.IsFalse(buffers.IsCurrent(Uri("b.txt"), "text"));
	}

	[TestMethod]
	public void GetOverlay_AnOverlayThatCannotBeCreated_IsNullAndLogsAWarningOnce()
	{
		var logger = new ListLogger();
		var buffers = new ClassicScriptOpenBuffers(logger, _ => throw new ArgumentException("Two paths name one file."));

		buffers.Set(Uri("a.txt"), "text", 1);

		// The project is read from disk instead, and the reason is logged for the unchanged texts once.
		Assert.IsNull(buffers.GetOverlay());
		Assert.IsNull(buffers.GetOverlay());
		Assert.AreEqual(1, logger.Entries.Count);
		Assert.AreEqual(LogLevel.Warning, logger.Entries[0].Level);
		Assert.IsInstanceOfType(logger.Entries[0].Exception, typeof(ArgumentException));
	}

	[TestMethod]
	public void ReferenceSource_TakesTheOverlayOutsideItsLock()
	{
		using var project = new NgProjectFixture();
		ClassicScriptReferenceSource? source = null;
		bool first = true;
		bool otherThreadFinished = false;

		source = new ClassicScriptReferenceSource(
			() => NgScripterOptionsBuilder.Create(project.CreateWorkspace()),
			() =>
			{
				if (first)
				{
					first = false;

					// Another thread uses the source while this callback runs: with the lock held across the callback, neither could go on.
					otherThreadFinished = Task.Run(() => source!.Refresh()).Wait(TimeSpan.FromSeconds(30.0));
				}

				return null;
			});

		_ = source.Environment;

		Assert.IsTrue(otherThreadFinished);
	}
}
