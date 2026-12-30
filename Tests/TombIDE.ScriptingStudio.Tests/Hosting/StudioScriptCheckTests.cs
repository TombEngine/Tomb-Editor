using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Tests.Languages;
using TombLib.Scripting.Building;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// The check of script files that the host names: each language answers as far as it can, and every file that was not checked is named with the reason.
/// </summary>
[TestClass]
public class StudioScriptCheckTests
{
	private const string Script = "[Language]\r\nFile= 0,English.txt\r\n\r\n[Title]\r\nLevel= data\\title,0\r\nLoadCamera= 0,0,0,0,0,0,0\r\n\r\n[Level]\r\nName= First Level\r\nLevel= data\\first,1\r\nLoadCamera= 0,0,0,0,0,0,0\r\n";
	private const string Strings = "[Strings]\r\nFirst Level\r\n\r\n[PSXStrings]\r\nPSX Text\r\n\r\n[PCStrings]\r\nPC Text\r\n";

	private static readonly TimeSpan s_long = TimeSpan.FromMinutes(1);

	private static void Seed(StudioHarness studio)
	{
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), Script);
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), Strings);
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Unused.txt"), "nothing\r\n");
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Picture.bmp"), "BM");
		_ = Directory.CreateDirectory(Path.Combine(studio.Root, "Engine"));
		File.WriteAllText(Path.Combine(studio.Root, "Engine", "Objects.h"), string.Empty);
	}

	private static Task<StudioHarness> StartAsync(LanguageFeatures? features = null)
		=> StudioHarness.StartAsync(Seed, configure: services =>
		{
			if (features is not null)
				LanguageModuleTests.ServeModules(services, TestProfiles.IrisScriptAndLua, new FakeLanguageModule("irisScript", features: () => features));
		});

	private static Task<StudioScriptCheck> CheckAsync(StudioHarness studio, TimeSpan limit, params string[] files)
		=> studio.Services.GetRequiredService<StudioProblems>().CheckAsync(files, limit);

	private static async Task<ScriptEditorView> OpenAsync(StudioHarness studio, string file)
		=> DocumentSession.GetView(await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(Path.Combine(studio.ScriptFolder, file), editorId: TextStudioEditor.Id))!;

	private static string Tell(StudioScriptCheck check)
		=> string.Join(", ", check.Unchecked.Select(static file => file.Path + " " + file.Reason));

	[TestMethod]
	public void AScriptIsCheckedAsAWhole_WithTheUnsavedText_AndTheClosedFiles() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		_ = await studio.Services.GetRequiredService<DocumentSession>().Closer.CloseAllAsync();

		StudioScriptCheck clean = await CheckAsync(studio, s_long, "Script.txt", "English.txt");

		Assert.AreEqual(string.Empty, Tell(clean));
		Assert.IsFalse(clean.Problems.Any(static problem => problem.Severity == DiagnosticSeverity.Error), string.Join("; ", clean.Problems));

		Assert.AreEqual("Missing.txt Missing, ../Outside.txt Missing, Picture.bmp NoChecks, Unused.txt NotUsed", Tell(await CheckAsync(studio, s_long, "Script.txt", "Missing.txt", "../Outside.txt", "Picture.bmp", "Unused.txt")));

		// The error is only in the editor, and the check that stops there says nothing of the strings.
		ScriptEditorView view = await OpenAsync(studio, "Script.txt");

		view.Editor.Document.Insert(view.Editor.Document.Text.IndexOf("LoadCamera", StringComparison.Ordinal), "NoSuchCommand= 1\r\n");

		StudioScriptCheck broken = await CheckAsync(studio, s_long, "English.txt");
		ScriptProblem error = broken.Problems.Single(static problem => problem.Severity == DiagnosticSeverity.Error);

		Assert.AreEqual("English.txt Stopped", Tell(broken));
		Assert.AreEqual(("script.txt", 5), (Path.GetFileName(error.FilePath)?.ToLowerInvariant(), error.Range?.Start.Line), error.ToString());
		Assert.IsFalse(File.ReadAllText(Path.Combine(studio.ScriptFolder, "Script.txt")).Contains("NoSuchCommand", StringComparison.Ordinal));
	});

	[TestMethod]
	public void ALanguageThatAnswersForOneFile_IsAskedForEach() => WpfTestHost.RunAsync(async () =>
	{
		var provider = new Words("Level");

		await using StudioHarness studio = await StartAsync(new LanguageFeatures { Diagnostics = provider });

		(await OpenAsync(studio, "Unused.txt")).Editor.Document.Insert(0, "Level\r\n");

		StudioScriptCheck check = await CheckAsync(studio, s_long, "Unused.txt", "English.txt");

		Assert.AreEqual(string.Empty, Tell(check));
		Assert.AreEqual("Unused.txt 0:0, English.txt 1:6", string.Join(", ", check.Problems.Select(static problem => $"{Path.GetFileName(problem.FilePath)} {problem.Range!.Value.Start.Line}:{problem.Range.Value.Start.Character}")));

		// One file that fails does not take the others with it.
		provider.FailsAt = "Unused.txt";
		check = await CheckAsync(studio, s_long, "Unused.txt", "English.txt");
		Assert.AreEqual(("Unused.txt Failed", 1), (Tell(check), check.Problems.Count));

		// A language that does not come to an end is not waited for.
		provider.FailsAt = null;
		provider.HangsAt = "English.txt";
		check = await CheckAsync(studio, TimeSpan.FromSeconds(2), "Unused.txt", "English.txt");
		Assert.AreEqual(("English.txt NotInTime", 1), (Tell(check), check.Problems.Count));

		using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

		_ = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
		{
			try
			{
				_ = await studio.Services.GetRequiredService<StudioProblems>().CheckAsync(["English.txt"], s_long, cancellation.Token);
			}
			catch (TaskCanceledException exception)
			{
				throw new OperationCanceledException(exception.Message, exception);
			}
		});
	});

	[TestMethod]
	public void ALanguageThatChecksByItself_IsWaitedForOnlyWithTheOpenFiles() => WpfTestHost.RunAsync(async () =>
	{
		var source = new OwnPace();

		await using StudioHarness studio = await StartAsync(new LanguageFeatures { DiagnosticsSource = source });

		(await OpenAsync(studio, "Script.txt")).Editor.Document.Insert(0, "; typed\r\n");

		Assert.AreEqual("English.txt NotOpen, Script.txt NotInTime", Tell(await CheckAsync(studio, TimeSpan.FromSeconds(1), "Script.txt", "English.txt")));

		source.Version = long.MaxValue;

		StudioScriptCheck check = await CheckAsync(studio, s_long, "Script.txt", "English.txt");

		Assert.AreEqual(("English.txt NotOpen", 1), (Tell(check), check.Problems.Count));

		source.Version = null;
		check = await CheckAsync(studio, s_long, "Script.txt");
		Assert.AreEqual(("Script.txt NotConfirmed", 1), (Tell(check), check.Problems.Count), "It says what it has, but not of which text.");
	});

	[TestMethod]
	public void ALanguageWithoutChecks_SaysSo() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(LanguageFeatures.None);

		Assert.AreEqual("Script.txt NoChecks", Tell(await CheckAsync(studio, s_long, "Script.txt")));
		Assert.AreEqual(string.Empty, Tell(await CheckAsync(studio, s_long)));
	});

	// Finds a word, once in each file.
	private sealed class Words(string word) : IDiagnosticsProvider
	{
		public string? FailsAt { get; set; }

		public string? HangsAt { get; set; }

		public async Task<IReadOnlyList<Diagnostic>> GetDiagnosticsAsync(DiagnosticsRequest request, CancellationToken cancellationToken = default)
		{
			string name = Path.GetFileName(request.DocumentUri.LocalPath)!;

			if (name == FailsAt)
				throw new InvalidOperationException("The check has a fault.");

			// It does not look at the token, as a language may do.
			if (name == HangsAt)
				await Task.Delay(Timeout.Infinite, CancellationToken.None);

			return request.DocumentText.IndexOf(word, StringComparison.Ordinal) is >= 0 and int offset ? [new Diagnostic(DiagnosticSeverity.Warning, "The word is there.", new TextRange(offset, word.Length))] : [];
		}
	}

	private sealed class OwnPace : IDiagnosticsSource
	{
		public event EventHandler<DiagnosticsChangedEventArgs>? DiagnosticsChanged
		{
			add { }
			remove { }
		}

		public long? Version { get; set; } = 0;

		public DiagnosticsSnapshot GetDiagnostics(DocumentUri documentUri)
			=> new([new Diagnostic(DiagnosticSeverity.Warning, "Something is wrong.", new TextRange(0, 1))], Version);
	}
}
