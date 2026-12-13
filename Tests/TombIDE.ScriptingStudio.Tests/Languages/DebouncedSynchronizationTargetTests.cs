using Nickelony.CodeKit.LanguageFeatures.Synchronization;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The hold on the text changes that a synchronizer reports to a language service (review item S3 of round 6): a burst of keystrokes is one update with the newest
/// text, and every other kind of report keeps its order.
/// </summary>
[TestClass]
public class DebouncedSynchronizationTargetTests
{
	private static readonly TimeSpan s_delay = TimeSpan.FromMilliseconds(60);

	private static readonly DocumentUri s_first = DocumentUri.FromLocalPath(Path.Combine(Path.GetTempPath(), "first.txt"));
	private static readonly DocumentUri s_second = DocumentUri.FromLocalPath(Path.Combine(Path.GetTempPath(), "second.txt"));

	[TestMethod]
	public void ABurstOfUpdates_ReachesTheServiceOnce_WithTheNewestTextAndVersion() => WpfTestHost.RunAsync(async () =>
	{
		var inner = new RecordingTarget();

		using var target = new DebouncedSynchronizationTarget(inner, UiDispatcher.FromCurrent(), s_delay);

		target.OpenDocument(s_first, "a", 1);

		for (int version = 2; version <= 11; version++)
			target.UpdateDocument(s_first, "text " + version, version);

		Assert.AreEqual(0, inner.Count("update"), "Nothing reaches the service while the edits go on.");

		await SettleAsync(target, inner);

		CollectionAssert.AreEqual(new[] { "open first 1", "update first 11 text 11" }, inner.Log.Where(static entry => entry.Contains("first", StringComparison.Ordinal)).ToArray());
	});

	[TestMethod]
	public void TwoDocuments_HoldTheirOwnUpdates() => WpfTestHost.RunAsync(async () =>
	{
		var inner = new RecordingTarget();

		using var target = new DebouncedSynchronizationTarget(inner, UiDispatcher.FromCurrent(), s_delay);

		target.UpdateDocument(s_first, "one", 2);
		target.UpdateDocument(s_second, "two", 5);
		target.UpdateDocument(s_first, "three", 3);

		await SettleAsync(target, inner);

		CollectionAssert.AreEquivalent(new[] { "update first 3 three", "update second 5 two" }, inner.Log.Where(static entry => entry.StartsWith("update first", StringComparison.Ordinal) || entry.StartsWith("update second", StringComparison.Ordinal)).ToArray());
	});

	[TestMethod]
	public void ASave_DeliversTheHeldUpdateFirst() => WpfTestHost.RunAsync(() =>
	{
		var inner = new RecordingTarget();

		using var target = new DebouncedSynchronizationTarget(inner, UiDispatcher.FromCurrent(), TimeSpan.FromMinutes(5));

		target.UpdateDocument(s_first, "saved text", 4);
		target.MarkDocumentSaved(s_first);

		CollectionAssert.AreEqual(new[] { "update first 4 saved text", "saved first" }, inner.Log);

		return Task.CompletedTask;
	});

	[TestMethod]
	public void ACloseAndARename_DropTheHeldUpdate() => WpfTestHost.RunAsync(async () =>
	{
		var inner = new RecordingTarget();

		using var target = new DebouncedSynchronizationTarget(inner, UiDispatcher.FromCurrent(), s_delay);

		target.UpdateDocument(s_first, "late", 2);
		target.CloseDocument(s_first);
		target.UpdateDocument(s_second, "moving", 2);
		target.RenameDocument(s_second, s_first, "moved", 3);

		await SettleAsync(target, inner);

		CollectionAssert.AreEqual(new[] { "close first", "rename second first 3 moved" }, inner.Log.Where(static entry => !entry.StartsWith("update marker", StringComparison.Ordinal)).ToArray(), "Neither the close nor the rename is followed by the older text.");
	});

	[TestMethod]
	public void ADisposedTarget_DeliversNothingMore() => WpfTestHost.RunAsync(async () =>
	{
		var inner = new RecordingTarget();
		var target = new DebouncedSynchronizationTarget(inner, UiDispatcher.FromCurrent(), s_delay);

		target.UpdateDocument(s_first, "never", 2);
		target.Dispose();
		target.UpdateDocument(s_first, "never either", 3);

		using var marker = new DebouncedSynchronizationTarget(inner, UiDispatcher.FromCurrent(), s_delay);

		await SettleAsync(marker, inner);

		Assert.AreEqual(0, inner.Log.Count(static entry => entry.StartsWith("update first", StringComparison.Ordinal)));
	});

	// The marker update has the same delay and is armed after everything above, so once it arrived, no update armed before it is still on its way.
	private static async Task SettleAsync(DebouncedSynchronizationTarget target, RecordingTarget inner)
	{
		target.UpdateDocument(DocumentUri.FromLocalPath(Path.Combine(Path.GetTempPath(), "marker.txt")), "marker", 1);

		await WpfTestHost.WaitUntilAsync(() => inner.Log.Any(static entry => entry.StartsWith("update marker", StringComparison.Ordinal)), "the marker update to arrive after the delay");
	}

	private sealed class RecordingTarget : IDocumentSynchronizationTarget
	{
		private readonly List<string> _log = [];

		public List<string> Log
		{
			get
			{
				lock (_log)
					return [.. _log];
			}
		}

		public int Count(string kind)
			=> Log.Count(entry => entry.StartsWith(kind, StringComparison.Ordinal));

		public void OpenDocument(DocumentUri documentUri, string documentText, long? documentVersion = null)
			=> Add($"open {Name(documentUri)} {documentVersion}");

		public void UpdateDocument(DocumentUri documentUri, string documentText, long? documentVersion = null)
			=> Add($"update {Name(documentUri)} {documentVersion} {documentText}");

		public void RenameDocument(DocumentUri oldDocumentUri, DocumentUri newDocumentUri, string documentText, long? documentVersion = null)
			=> Add($"rename {Name(oldDocumentUri)} {Name(newDocumentUri)} {documentVersion} {documentText}");

		public void CloseDocument(DocumentUri documentUri)
			=> Add($"close {Name(documentUri)}");

		public void MarkDocumentSaved(DocumentUri documentUri)
			=> Add($"saved {Name(documentUri)}");

		private static string Name(DocumentUri documentUri)
			=> Path.GetFileNameWithoutExtension(documentUri.LocalPath);

		private void Add(string entry)
		{
			lock (_log)
				_log.Add(entry);
		}
	}
}
