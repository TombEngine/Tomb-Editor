using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.Themes;
using Nickelony.Toolkit.LocalPaths;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The typing latency check for decision D2: keystrokes in the middle of a 5k-line ClassicScript on the real host, with the generic
/// grammar and the semantic tokens of the language service on top, measured from the keystroke to the final colours.
/// </summary>
/// <remarks>
/// The measurement is slow (about a minute) and depends on the load of the machine, so it runs only when the environment variable
/// <c>TOMBLIB_SCRIPTING_PERF</c> is set to <c>1</c>; <c>TOMBLIB_SCRIPTING_PERF_OUT</c> names a file that gets the figures. The pass
/// criterion is the one of the plan: no keystroke above 250 ms to the final colours. A short variant always runs (20 keystrokes, a
/// limit of one second), which is too generous to flake on a loaded machine and still catches a whole-document re-tokenize of a 5k-line
/// script, an order of magnitude over the figures of the plan.
/// </remarks>
[TestClass]
public class ScriptTypingLatencyTests
{
	private const int Runs = 3;
	private const int WarmUpKeystrokes = 20;
	private const int Keystrokes = 200;
	private const double LimitMilliseconds = 250.0;
	private const int SmokeWarmUpKeystrokes = 5;
	private const int SmokeKeystrokes = 20;
	private const double SmokeLimitMilliseconds = 1000.0;

	private const string Payload =
		"Customize= CUST_KEEP_LARA_HP, 4, 248, 2195\nAddEffect= 12, ADD_SMOKE, FADD_NONE, 7, -59, 235\n; a comment about the effect\n";

	[TestMethod]
	public void Typing_InTheMiddleOfA5kLineScript_NeverTakesAWholeSecondToTheFinalColours_Smoke()
	{
		Series? series = null;
		Exception? failure = null;

		WpfTest.Run(
			async () =>
			{
				try
				{
					series = await MeasureAsync(SmokeWarmUpKeystrokes, SmokeKeystrokes);
				}
				catch (Exception exception)
				{
					failure = exception;
				}
			},
			TimeSpan.FromMinutes(2));

		if (failure is not null)
			throw failure;

		double worst = series.Required().FinalColours.Max();

		Assert.IsTrue(worst <= SmokeLimitMilliseconds, $"A keystroke took {worst:F1} ms to the final colours (smoke limit {SmokeLimitMilliseconds} ms); the figures of the plan are an order of magnitude lower, so the editor re-tokenizes more than the edited line.");
	}

	[TestMethod]
	public void Typing_InTheMiddleOfA5kLineScript_NeverTakesMoreThan250MillisecondsToTheFinalColours()
	{
		if (Environment.GetEnvironmentVariable("TOMBLIB_SCRIPTING_PERF") != "1")
			Assert.Inconclusive("Set TOMBLIB_SCRIPTING_PERF=1 to run the typing latency measurement.");

		List<Series> runs = [];
		Exception? failure = null;

		// One STA thread for each run, so the runs share nothing but the process (the grammar cache and the JIT), as the spike's processes did.
		for (int run = 1; run <= Runs; run++)
		{
			Series? series = null;

			WpfTest.Run(
				async () =>
				{
					try
					{
						series = await MeasureAsync();
					}
					catch (Exception exception)
					{
						failure = exception;
					}
				},
				TimeSpan.FromMinutes(3));

			if (failure is not null)
				throw failure;

			runs.Add(series.Required());
		}

		string report = Report(runs);

		Console.WriteLine(report);

		if (Environment.GetEnvironmentVariable("TOMBLIB_SCRIPTING_PERF_OUT") is { Length: > 0 } outputPath)
			File.WriteAllText(outputPath, report);

		double worst = runs.Max(static series => series.FinalColours.Max());

		Assert.IsTrue(worst <= LimitMilliseconds, $"A keystroke took {worst:F1} ms to the final colours (limit {LimitMilliseconds} ms).{Environment.NewLine}{report}");
	}

	private static async Task<Series> MeasureAsync(int warmUpKeystrokes = WarmUpKeystrokes, int keystrokes = Keystrokes)
	{
		string root = Path.Combine(Path.GetTempPath(), "TombLibScriptingWpfTests", Guid.NewGuid().ToString("N"));
		string engine = Path.Combine(root, "Engine");
		string scripts = Path.Combine(engine, "script");

		Directory.CreateDirectory(scripts);
		File.WriteAllText(Path.Combine(engine, "Objects.h"), string.Empty);

		string text = BuildScript(5000);
		string scriptPath = Path.Combine(scripts, "script.txt");

		File.WriteAllText(scriptPath, text);

		try
		{
			ScriptResourceLocator resources = new(AppContext.BaseDirectory);
			LanguageBinding binding = new(ClassicScriptIds.Language, ".", ["*.txt"], []);
			ScriptEngineProfile profile = new(new("trng"), [binding], [], [], [], null);
			ScriptWorkspace workspace = new(root, scripts, engine, profile, resources);
			LanguageBindingContext context = LanguageBindingContext.Create(workspace, binding, new ClassicScriptOptions(), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);

			ClassicScriptLanguage language = new();

			await using ILanguageFeatureSet set = language.CreateFeatures(context);

			LanguageFeatures features = set.Features;
			ISemanticTokensSource tokens = features.SemanticTokens ?? throw new AssertFailedException("ClassicScript publishes semantic tokens.");
			IDocumentSynchronizationTargetAccess sync = new(features);
			DocumentUri uri = DocumentUri.FromLocalPath(scriptPath);

			using ScriptEditorView view = new("script.txt #1", language, resources);

			ColorTheme theme = ScriptHighlightingTestsTheme.Create();

			view.Theme = theme;

			Window window = new()
			{
				Content = view,
				Width = 1400,
				Height = 1000,
				Left = -4000,
				Top = 0,
				ShowInTaskbar = false,
				ShowActivated = false
			};

			window.Show();

			long version = 1;
			long publishedTimestamp = 0;
			long publishedVersion = 0;

			tokens.SemanticTokensUpdated += (_, e) =>
			{
				Volatile.Write(ref publishedTimestamp, Stopwatch.GetTimestamp());
				Volatile.Write(ref publishedVersion, e.Version ?? 0);
			};

			view.Attach(uri, features);
			view.Editor.Text = text;
			sync.Open(uri, text, version);

			await WpfTest.WaitUntilAsync(() => !view.Highlighting.IsHidden && Volatile.Read(ref publishedVersion) >= version, TimeSpan.FromSeconds(60), "the script to be shown with its semantic tokens");
			await Task.Delay(500);

			// The caret goes to the next blank line below the middle of the script, where a command is typed as in the spike.
			var document = view.Editor.Document;
			var line = document.GetLineByNumber(2500);

			while (line.Length != 0)
				line = line.NextLine;

			view.Editor.CaretOffset = line.Offset;
			view.Editor.ScrollToLine(line.LineNumber);
			view.Editor.Focus();

			await Task.Delay(300);

			FrameWatcher frames = new();
			long tokenizedTimestamp = 0;
			int expectedLine = -1;
			long keyTicks = 0;

			view.Highlighting.RequireSession().LineColorsChanged += (_, e) =>
			{
				if (Volatile.Read(ref keyTicks) != 0 && e.FirstLineIndex <= Volatile.Read(ref expectedLine) && Volatile.Read(ref expectedLine) <= e.LastLineIndex)
					Interlocked.CompareExchange(ref tokenizedTimestamp, Stopwatch.GetTimestamp(), 0);
			};

			List<double> layout = [];
			List<double> frame = [];
			List<double> grammar = [];
			List<double> semantic = [];
			List<double> final = [];

			for (int i = 0; i < warmUpKeystrokes + keystrokes; i++)
			{
				string typed = Payload[i % Payload.Length].ToString();

				Interlocked.Exchange(ref tokenizedTimestamp, 0);
				Volatile.Write(ref expectedLine, view.Editor.TextArea.Caret.Line - 1);

				long start = Stopwatch.GetTimestamp();

				Volatile.Write(ref keyTicks, start);

				version++;
				view.Editor.TextArea.PerformTextInput(typed);
				view.Editor.UpdateLayout();

				long layoutEnd = Stopwatch.GetTimestamp();

				// The document view of the studio reports the text to the language after the publish delay; here it is at once.
				sync.Update(uri, view.Editor.Text, version);

				long frameTimestamp = await frames.FrameAfterAsync(start);

				await WpfTest.WaitUntilAsync(
					() => (Volatile.Read(ref tokenizedTimestamp) != 0 || !char.IsLetterOrDigit(typed[0])) && Volatile.Read(ref publishedVersion) >= version,
					TimeSpan.FromSeconds(5),
					"the grammar and the semantic tokens of the keystroke");

				long tokenizedAt = Volatile.Read(ref tokenizedTimestamp);
				long publishedAt = Volatile.Read(ref publishedTimestamp);

				long lastEvent = Math.Max(Math.Max(tokenizedAt, publishedAt), frameTimestamp);
				long finalFrame = await frames.FrameAfterAsync(lastEvent);

				if (i >= warmUpKeystrokes)
				{
					layout.Add(Milliseconds(start, layoutEnd));
					frame.Add(Milliseconds(start, frameTimestamp));
					grammar.Add(tokenizedAt == 0 ? 0.0 : Milliseconds(start, tokenizedAt));
					semantic.Add(Milliseconds(start, publishedAt));
					final.Add(Milliseconds(start, Math.Max(finalFrame, lastEvent)));
				}

				await Task.Delay(25);
			}

			frames.Dispose();
			window.Content = null;
			window.Close();

			return new Series(layout, frame, grammar, semantic, final);
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	private static string BuildScript(int lineCount)
	{
		StringBuilder text = new("[Language]\nFile= 0,English.txt\n\n");
		int line = 3;

		while (line < lineCount)
		{
			text.Append("[Level]\n");
			text.Append("Name= Caves ").Append(line).Append('\n');
			text.Append("Level= DATA\\CAVES, 105\n");
			text.Append("Customize= CUST_KEEP_LARA_HP, 4, $248, 2195\n");
			text.Append("AddEffect= 12, ADD_SMOKE, FADD_NONE, 7, -59, 235\n");
			text.Append("; a comment about the effect\n");
			text.Append('\n');
			line += 7;
		}

		return text.ToString();
	}

	private static double Milliseconds(long from, long to)
		=> (to - from) * 1000.0 / Stopwatch.Frequency;

	private static string Report(List<Series> runs)
	{
		StringBuilder report = new();

		report.AppendLine(CultureInfo.InvariantCulture, $"Typing latency, {Runs} runs of {Keystrokes} keystrokes in a 5k-line ClassicScript (generic grammar and semantic tokens), milliseconds.");

		foreach ((string name, Func<Series, List<double>> select) in new (string, Func<Series, List<double>>)[]
		{
			("Keystroke to layout done", static series => series.Layout),
			("Keystroke to first frame", static series => series.Frame),
			("Keystroke to grammar tokens of the line", static series => series.Grammar),
			("Keystroke to semantic tokens published", static series => series.Semantic),
			("Keystroke to final colours painted", static series => series.FinalColours)
		})
		{
			for (int run = 0; run < runs.Count; run++)
				report.AppendLine(CultureInfo.InvariantCulture, $"{name}, run {run + 1}: {Format(select(runs[run]))}");

			report.AppendLine(CultureInfo.InvariantCulture, $"{name}, pooled: {Format([.. runs.SelectMany(select)])}");
		}

		return report.ToString();
	}

	private static string Format(List<double> values)
	{
		double[] sorted = [.. values.OrderBy(static value => value)];

		return string.Create(CultureInfo.InvariantCulture, $"median {Percentile(sorted, 0.5):F2} / p95 {Percentile(sorted, 0.95):F2} / max {sorted[^1]:F2}");
	}

	private static double Percentile(double[] sorted, double fraction)
		=> sorted[Math.Min(sorted.Length - 1, (int)Math.Ceiling(fraction * sorted.Length) - 1)];

	private sealed record Series(List<double> Layout, List<double> Frame, List<double> Grammar, List<double> Semantic, List<double> FinalColours);

	/// <summary>
	/// Gives the one frame after a time: <c>CompositionTarget.Rendering</c> fires for every frame, after layout.
	/// </summary>
	private sealed class FrameWatcher : IDisposable
	{
		private long _lastFrame;
		private TaskCompletionSource<long>? _next;

		public FrameWatcher()
			=> CompositionTarget.Rendering += HandleRendering;

		/// <summary>The time of the first frame at or after <paramref name="ticks"/>, or the current time when none came within 250 ms.</summary>
		public async Task<long> FrameAfterAsync(long ticks)
		{
			if (_lastFrame >= ticks)
				return _lastFrame;

			_next ??= new TaskCompletionSource<long>();

			Task<long> next = _next.Task;

			if (await Task.WhenAny(next, Task.Delay(250)) == next)
				return next.Result;

			return Stopwatch.GetTimestamp();
		}

		public void Dispose()
			=> CompositionTarget.Rendering -= HandleRendering;

		private void HandleRendering(object? sender, EventArgs e)
		{
			long now = Stopwatch.GetTimestamp();

			_lastFrame = now;

			TaskCompletionSource<long>? next = _next;

			_next = null;
			next?.TrySetResult(now);
		}
	}

	/// <summary>
	/// The synchronization target of the feature set, which the studio's document view reports the text to.
	/// </summary>
	private sealed class IDocumentSynchronizationTargetAccess
	{
		private readonly Nickelony.CodeKit.LanguageFeatures.Synchronization.IDocumentSynchronizationTarget _target;

		public IDocumentSynchronizationTargetAccess(LanguageFeatures features)
			=> _target = features.DocumentSynchronization ?? throw new AssertFailedException("ClassicScript takes the texts through its synchronization target.");

		public void Open(DocumentUri uri, string text, long version)
			=> _target.OpenDocument(uri, text, version);

		public void Update(DocumentUri uri, string text, long version)
			=> _target.UpdateDocument(uri, text, version);
	}
}
