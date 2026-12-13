using Nickelony.CodeKit.LanguageFeatures.Synchronization;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.Languages;

/// <summary>
/// Passes the documents that a synchronizer reports on to a language service, and holds the text changes of a document back until its edits settle, so a burst of
/// keystrokes reaches the service as one update with the newest text.
/// </summary>
/// <remarks>
/// <para>
/// Only <see cref="UpdateDocument"/> waits. An open, a rename, a save and a close pass at once, and each of them keeps the order the service expects: a save first
/// delivers the update it held (the target applies a save after the text it was given), while a rename and a close drop it, because the rename carries the text and
/// the close ends the document. The update that finally arrives carries the newest text and the newest version, so a version check of the service sees no gap.
/// </para>
/// <para>
/// The delays run on the dispatcher it is given, so the held update reaches the service on the UI thread, as an update without a delay does.
/// </para>
/// </remarks>
internal sealed class DebouncedSynchronizationTarget : IDocumentSynchronizationTarget, IDisposable
{
	private readonly IDocumentSynchronizationTarget _inner;
	private readonly IUiDispatcher _dispatcher;
	private readonly TimeSpan _delay;
	private readonly object _gate = new();
	private readonly Dictionary<DocumentUri, PendingUpdate> _pending = [];

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="DebouncedSynchronizationTarget"/> class.
	/// </summary>
	/// <param name="inner">The service that receives the documents.</param>
	/// <param name="dispatcher">The dispatcher that runs the delays and delivers the held updates.</param>
	/// <param name="delay">How long a document must be left alone before its newest text is delivered.</param>
	public DebouncedSynchronizationTarget(IDocumentSynchronizationTarget inner, IUiDispatcher dispatcher, TimeSpan delay)
	{
		_inner = inner;
		_dispatcher = dispatcher;
		_delay = delay;
	}

	/// <inheritdoc/>
	public void OpenDocument(DocumentUri documentUri, string documentText, long? documentVersion = null)
	{
		Drop(documentUri);
		_inner.OpenDocument(documentUri, documentText, documentVersion);
	}

	/// <inheritdoc/>
	public void UpdateDocument(DocumentUri documentUri, string documentText, long? documentVersion = null)
	{
		lock (_gate)
		{
			if (_isDisposed)
				return;

			if (_pending.Remove(documentUri, out PendingUpdate? previous))
				previous.Cancel();

			var update = new PendingUpdate(documentText, documentVersion);

			_pending[documentUri] = update;
			update.SetTimer(_dispatcher.Schedule(_delay, () => Deliver(documentUri, update)));
		}
	}

	/// <inheritdoc/>
	public void RenameDocument(DocumentUri oldDocumentUri, DocumentUri newDocumentUri, string documentText, long? documentVersion = null)
	{
		Drop(oldDocumentUri);
		Drop(newDocumentUri);
		_inner.RenameDocument(oldDocumentUri, newDocumentUri, documentText, documentVersion);
	}

	/// <inheritdoc/>
	public void CloseDocument(DocumentUri documentUri)
	{
		Drop(documentUri);
		_inner.CloseDocument(documentUri);
	}

	/// <inheritdoc/>
	public void MarkDocumentSaved(DocumentUri documentUri)
	{
		PendingUpdate? held = Take(documentUri);

		if (held is not null)
			_inner.UpdateDocument(documentUri, held.Text, held.Version);

		_inner.MarkDocumentSaved(documentUri);
	}

	/// <summary>
	/// Drops every held update. Documents that were open stay open on the service: the owner of the synchronizer closes them.
	/// </summary>
	public void Dispose()
	{
		lock (_gate)
		{
			if (_isDisposed)
				return;

			_isDisposed = true;

			foreach (PendingUpdate update in _pending.Values)
				update.Cancel();

			_pending.Clear();
		}
	}

	private void Deliver(DocumentUri documentUri, PendingUpdate update)
	{
		lock (_gate)
		{
			// A newer update, a rename, a close or the disposal replaced this one while its delay ran out.
			if (!_pending.TryGetValue(documentUri, out PendingUpdate? current) || !ReferenceEquals(current, update))
				return;

			_ = _pending.Remove(documentUri);
		}

		_inner.UpdateDocument(documentUri, update.Text, update.Version);
	}

	private PendingUpdate? Take(DocumentUri documentUri)
	{
		lock (_gate)
		{
			if (!_pending.Remove(documentUri, out PendingUpdate? update))
				return null;

			update.Cancel();

			return update;
		}
	}

	private void Drop(DocumentUri documentUri)
		=> _ = Take(documentUri);

	private sealed class PendingUpdate(string text, long? version)
	{
		private IDisposable? _timer;

		public string Text { get; } = text;

		public long? Version { get; } = version;

		public void SetTimer(IDisposable timer)
			=> _timer = timer;

		public void Cancel()
			=> _timer?.Dispose();
	}
}
