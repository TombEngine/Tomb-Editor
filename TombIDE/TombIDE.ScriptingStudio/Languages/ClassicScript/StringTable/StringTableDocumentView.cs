using Nickelony.CodeKit.Documents.Views;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;

namespace TombIDE.ScriptingStudio.Languages.ClassicScript.StringTable;

/// <summary>
/// The string table as a second view of its document (plan phase 6, string table editor): the document store keeps the text, this view holds a copy of it
/// and publishes each change of a row at once, so the code view of the same file follows live and the dirty state, the save, the reload and the
/// language server mirror are the ones of the document.
/// </summary>
/// <remarks>
/// <para>
/// The coordinator drives the view like a text view: it refreshes it with the text that the store holds (a change of the code view, a reload, an
/// undo), asks it to enter a delete lease, and merges a publication that was overtaken. The "buffer" of this view is a string, and
/// <see cref="Edit"/> is the one way a row changes it. The view never holds a change back (<c>publishDelay</c> zero), so it has no pending edits to
/// block a delete, a rename or a reload.
/// </para>
/// </remarks>
internal sealed class StringTableDocumentView : DocumentTextViewBase
{
	private bool _isReadOnly;

	/// <summary>
	/// Initializes a new instance of the <see cref="StringTableDocumentView"/> class.
	/// </summary>
	/// <param name="viewId">The id of the view.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	public StringTableDocumentView(string viewId, IUiDispatcher dispatcher)
		: base(viewId, dispatcher, TimeSpan.Zero)
	{
	}

	/// <summary>
	/// Occurs when the text changed because the document did (the code view, a reload, an undo), not because a row was edited here.
	/// </summary>
	public event EventHandler<StringTableTextReplacedEventArgs>? TextReplaced;

	/// <summary>
	/// Gets the text of the document as this view holds it.
	/// </summary>
	public string Text { get; private set; } = string.Empty;

	/// <summary>
	/// Gets a value indicating whether the view refuses edits: a delete or a move of the file is in progress.
	/// </summary>
	public bool IsLeased => _isReadOnly;

	/// <summary>
	/// Occurs when <see cref="IsLeased"/> changed.
	/// </summary>
	public event EventHandler? LeaseChanged;

	/// <summary>
	/// Replaces the text after a change of a row, and publishes it to the document.
	/// </summary>
	/// <param name="text">The new text.</param>
	public void Edit(string text)
	{
		Text = text;
		HandleTextChanged();
	}

	/// <inheritdoc/>
	protected override bool IsReadOnly
	{
		get => _isReadOnly;
		set
		{
			if (_isReadOnly == value)
				return;

			_isReadOnly = value;
			LeaseChanged?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <inheritdoc/>
	protected override string ReadText()
		=> Text;

	/// <inheritdoc/>
	protected override void ReplaceText(string text)
	{
		string before = Text;

		Text = text;

		if (!string.Equals(before, text, StringComparison.Ordinal))
			TextReplaced?.Invoke(this, new StringTableTextReplacedEventArgs(before, text));
	}
}

/// <summary>
/// The text of the document changed behind the string table.
/// </summary>
/// <param name="Before">The text the view held.</param>
/// <param name="After">The text it holds now.</param>
internal sealed class StringTableTextReplacedEventArgs(string before, string after) : EventArgs
{
	/// <summary>
	/// Gets the text the view held.
	/// </summary>
	public string Before { get; } = before;

	/// <summary>
	/// Gets the text it holds now.
	/// </summary>
	public string After { get; } = after;
}
