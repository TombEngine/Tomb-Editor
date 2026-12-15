using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.State;

namespace TombLib.Scripting.IrisScript.Completion;

/// <summary>
/// Offers the script files that an <c>#INCLUDE "</c> line can name, and hands every other request to the provider of the language.
/// </summary>
/// <remarks>
/// <para>
/// The file names come from the path of the document, not from its text, which is why the generic provider offers nothing after
/// <c>#INCLUDE </c> (the old studio did the same in its completion session). The list is the <c>.txt</c> files below the folder of the
/// document, except the document itself and the project state folder, as paths relative to that folder written with backslashes (the form
/// the "new file at caret" command writes too). Typing the opening quote triggers the list; the text that was typed after the quote is replaced.
/// </para>
/// </remarks>
public sealed class IrisScriptIncludeCompletionProvider : ICompletionProvider, ICompletionTriggerCharacters
{
	// The caret lies in the path of an include: the directive, then an opening quote, then the part of the path that was typed.
	private static readonly Regex s_includePathRegex = new("""^\s*#INCLUDE\s+"(?<typed>[^"]*)$""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private const int MaxItems = 2000;

	private readonly ICompletionProvider _inner;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptIncludeCompletionProvider"/> class.
	/// </summary>
	/// <param name="inner">The provider that answers every request that is not about the path of an include.</param>
	public IrisScriptIncludeCompletionProvider(ICompletionProvider inner)
		=> _inner = inner;

	/// <inheritdoc/>
	/// <remarks>
	/// The quote opens the files of an include; a space after an operator such as the comma opens the values of the argument at the caret,
	/// which the inner provider answers (<see cref="IrisScriptCompletionProvider"/>), and any other space opens nothing.
	/// </remarks>
	public IReadOnlyList<char> TriggerCharacters { get; } = ['"', ' '];

	/// <inheritdoc/>
	public async Task<IReadOnlyList<CompletionItem>> GetCompletionItemsAsync(CompletionRequest request, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(request);

		if (!TryGetTypedPath(request, out int pathOffset) || request.DocumentUri.LocalPath is not { } documentPath || GetDocumentFolder(documentPath) is not { } folder)
			return await _inner.GetCompletionItemsAsync(request, cancellationToken).ConfigureAwait(false);

		var replaced = TextRange.FromBounds(pathOffset, request.CaretOffset);

		return await Task.Run(() => ListFiles(folder, documentPath, replaced), cancellationToken).ConfigureAwait(false);
	}

	private static bool TryGetTypedPath(CompletionRequest request, out int pathOffset)
	{
		pathOffset = 0;

		string text = request.DocumentText;
		int caret = Math.Clamp(request.CaretOffset, 0, text.Length);
		int lineStart = caret == 0 ? 0 : text.LastIndexOf('\n', caret - 1) + 1;
		Match match = s_includePathRegex.Match(text[lineStart..caret]);

		if (!match.Success)
			return false;

		pathOffset = caret - match.Groups["typed"].Length;

		return true;
	}

	private static string? GetDocumentFolder(string documentPath)
		=> Path.GetDirectoryName(documentPath) is { Length: > 0 } folder && Directory.Exists(folder) ? folder : null;

	private static IReadOnlyList<CompletionItem> ListFiles(string folder, string documentPath, TextRange replaced)
	{
		var items = new List<CompletionItem>();

		try
		{
			var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MatchCasing = MatchCasing.CaseInsensitive };

			foreach (string file in Directory.EnumerateFiles(folder, "*.txt", options))
			{
				if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(documentPath), StringComparison.OrdinalIgnoreCase))
					continue;

				string relative = Path.GetRelativePath(folder, file).Replace('/', '\\');

				if (ProjectStateFolder.IsExcludedRelativePath(relative))
					continue;

				items.Add(new CompletionItem(relative)
				{
					Kind = CompletionItemKind.File,
					Detail = "Script file",
					TextEdit = new CompletionTextEdit(replaced, null, relative),
					FilterText = relative
				});

				if (items.Count >= MaxItems)
					break;
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A folder that cannot be listed offers what was found so far.
		}

		items.Sort(static (left, right) => string.Compare(left.Label, right.Label, StringComparison.OrdinalIgnoreCase));

		return items;
	}
}
