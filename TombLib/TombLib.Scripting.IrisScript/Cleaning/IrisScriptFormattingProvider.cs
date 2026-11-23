using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.CodeKit.Text;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.IrisScript.Cleaning;

/// <summary>
/// Formats a whole IrisScript document: the "Reindent Code" command of the previous studio, as a formatting provider.
/// </summary>
/// <remarks>
/// The spacing rules are those of the <see cref="IrisScriptDocumentFormatter"/> the provider was created with. Only lines
/// that change get an edit, and the line terminators of the document stay as they are.
/// </remarks>
public sealed class IrisScriptFormattingProvider : IFormattingProvider
{
	private readonly IrisScriptDocumentFormatter _formatter;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptFormattingProvider"/> class.
	/// </summary>
	/// <param name="formatter">The formatter that holds the spacing rules.</param>
	public IrisScriptFormattingProvider(IrisScriptDocumentFormatter formatter)
		=> _formatter = formatter;

	/// <inheritdoc/>
	public Task<WorkspaceEdit?> GetFormattingEditsAsync(FormattingRequest request, CancellationToken cancellationToken = default)
	{
		var snapshot = new StringTextSnapshot(request.DocumentText);
		var edits = new List<TextEdit>();

		foreach (ITextLine line in snapshot.Lines)
		{
			string lineText = snapshot.GetText(line.Offset, line.Length);
			string formatted = _formatter.FormatSingleLine(lineText);

			if (formatted == lineText)
				continue;

			int lineIndex = line.LineNumber - 1;
			var range = new TextPositionRange(new TextPosition(lineIndex, 0), new TextPosition(lineIndex, line.Length));

			edits.Add(new TextEdit(range, formatted));
		}

		WorkspaceEdit? result = edits.Count == 0 ? null : new WorkspaceEdit([new TextDocumentEdit(request.DocumentUri, edits)]);

		return Task.FromResult(result);
	}
}
