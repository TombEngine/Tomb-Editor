using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Identifiers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.IrisScript.Commands;
using TombLib.Scripting.IrisScript.Mnemonics;
using TombLib.Scripting.IrisScript.Services;

namespace TombLib.Scripting.IrisScript.Completion;

/// <summary>
/// Builds completion items for IrisScript documents.
/// </summary>
public sealed class IrisScriptCompletionProvider : ICompletionProvider
{
	private static readonly Regex FlagSyntaxRegex = new(@"\(.*_\.*\)");

	// The sections that hold text strings: they have no commands to complete on a new line.
	private static readonly HashSet<string> StringSections = new(StringComparer.OrdinalIgnoreCase) { "Strings", "PSXStrings", "PCStrings", "ExtraNG" };

	// The directive and what follows it: the path that a line of it holds is not something this provider completes.
	private static readonly Regex IncludeArgumentRegex = new(@"^\s*#INCLUDE\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	// The words after a #DEFINE or #FIRST_ID: a value (or the name of a #DEFINE) that is no command, section or directive, and that may name a mnemonic constant, so the constants are offered
	// for a word of any line.
	private static readonly Regex DirectiveValueRegex = new(@"^\s*#(?:DEFINE|FIRST_ID)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private readonly IIrisScriptCommandService _commandService;
	private readonly IrisScriptMnemonicCatalogService _mnemonicCatalogService;
	private readonly IrisScriptCommandCatalogService _commandCatalogService;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptCompletionProvider"/> class.
	/// </summary>
	/// <param name="commandService">The command service used to resolve command context.</param>
	/// <param name="mnemonicCatalogService">The mnemonic catalog service used to source mnemonic items.</param>
	/// <param name="commandCatalogService">
	/// The command catalog service used to source command and section items, or <see langword="null"/> for the one over the default
	/// reference source.
	/// </param>
	public IrisScriptCompletionProvider(
		IIrisScriptCommandService commandService,
		IrisScriptMnemonicCatalogService mnemonicCatalogService,
		IrisScriptCommandCatalogService? commandCatalogService = null)
	{
		_commandService = commandService;
		_mnemonicCatalogService = mnemonicCatalogService;
		_commandCatalogService = commandCatalogService ?? new();
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<CompletionItem>> GetCompletionItemsAsync(CompletionRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(GetCompletionItems(request));
	}

	/// <summary>
	/// Gets the completion items for the given request.
	/// </summary>
	/// <param name="request">The completion request.</param>
	/// <returns>The completion items, or an empty list when no completion applies.</returns>
	public IReadOnlyList<CompletionItem> GetCompletionItems(CompletionRequest request)
	{
		ArgumentNullException.ThrowIfNull(request);

		var source = new StringTextSnapshot(request.DocumentText);
		CompletionContext trigger = request.Context;

		if (trigger == IrisScriptCompletionTriggers.EmptyLine)
			return GetNewLineCompletionItems(source, request.CaretOffset);

		if (trigger == IrisScriptCompletionTriggers.Contextual)
			return GetContextualCompletionItems(source, request.CaretOffset);

		if (trigger == IrisScriptCompletionTriggers.Word)
			return GetWordCompletionItems(request.DocumentText, request.CaretOffset);

		// A space typed after an operator (the comma of the next argument, the '=' of the first, the '+' of a flag sum) opens the values of the
		// argument at the caret. Any other space opens nothing, so a space in a name or a comment shows no list.
		if (trigger.TriggerCharacter == ' ')
			return IsSpaceAfterOperator(source, request.CaretOffset) ? GetContextualCompletionItems(source, request.CaretOffset) : [];

		// The generic editor host asks with an invoked request (Ctrl+Space, a typed word) or with a trigger character, so the provider
		// resolves everything from the caret.
		return GetCaretCompletionItems(source, request);
	}

	private IReadOnlyList<CompletionItem> GetCaretCompletionItems(ITextSnapshot source, CompletionRequest request)
	{
		ITextLine line = source.GetLineByOffset(request.CaretOffset);
		string beforeCaret = source.GetText(line.Offset, request.CaretOffset - line.Offset);

		// The path of an #INCLUDE line is no command, section or directive; the file names are offered by IrisScriptIncludeCompletionProvider, not here.
		if (IncludeArgumentRegex.IsMatch(beforeCaret))
			return [];

		// The words after the keyword of #DEFINE or #FIRST_ID are values, so they complete to the mnemonic constants.
		if (DirectiveValueRegex.IsMatch(beforeCaret))
			return GetWordCompletionItems(request.DocumentText, request.CaretOffset);

		// Before the first '=' of a line is the command, the section or the directive that the line starts with.
		if (!beforeCaret.Contains('=', StringComparison.Ordinal))
			return GetNewLineCompletionItems(source, request.CaretOffset);

		IReadOnlyList<CompletionItem> contextual = GetContextualCompletionItems(source, request.CaretOffset);

		return contextual.Count > 0 ? contextual : GetWordCompletionItems(request.DocumentText, request.CaretOffset);
	}

	// The caret follows a typed space, and the character before it is one of the operators after which the values
	// of the argument are offered; the line has its '=', no comment and no include path.
	private static bool IsSpaceAfterOperator(ITextSnapshot source, int caretOffset)
	{
		ITextLine line = source.GetLineByOffset(caretOffset);
		string beforeCaret = source.GetText(line.Offset, caretOffset - line.Offset);

		if (beforeCaret.Length < 2 || beforeCaret[^1] != ' ' || beforeCaret.Contains(';', StringComparison.Ordinal) || IncludeArgumentRegex.IsMatch(beforeCaret))
			return false;

		return beforeCaret.Contains('=', StringComparison.Ordinal) && beforeCaret[^2] is '=' or ',' or '_' or '+' or '-' or '*' or '/';
	}

	private IReadOnlyList<CompletionItem> GetNewLineCompletionItems(ITextSnapshot source, int caretOffset)
	{
		string? currentSection = _commandService.GetCurrentSectionName(source, caretOffset);

		if (currentSection is not null && StringSections.Contains(currentSection))
			return [];

		var items = new List<CompletionItem>();

		AddItems(items, _commandCatalogService.OldCommands, "=", IrisScriptCompletionKinds.OldCommand);
		AddItems(items, _commandCatalogService.NewCommands.Where(name => !name.StartsWith('#')), "=", IrisScriptCompletionKinds.NewCommand);
		AddItems(items, _commandCatalogService.Sections.Select(section => $"[{section}]"), string.Empty, CompletionItemKind.Section);

		items.Add(CreateItem("#INCLUDE ", "#INCLUDE ", CompletionItemKind.Directive));
		items.Add(CreateItem("#DEFINE ", "#DEFINE ", CompletionItemKind.Directive));
		items.Add(CreateItem("#FIRST_ID ", "#FIRST_ID ", CompletionItemKind.Directive));

		return SortAlphabetically(items);
	}

	private IReadOnlyList<CompletionItem> GetContextualCompletionItems(ITextSnapshot source, int caretOffset)
	{
		string? syntax = _commandService.GetCommandSyntax(source, caretOffset);

		if (string.IsNullOrEmpty(syntax))
			return [];

		if (!FlagSyntaxRegex.IsMatch(syntax) && !syntax.Contains("ENABLED", StringComparison.OrdinalIgnoreCase) && !syntax.Contains("DISABLED", StringComparison.OrdinalIgnoreCase))
			return [];

		string[] arguments = syntax.Split(',');

		// The request carries no argument index, so it is always resolved from the caret position.
		int argumentIndex = _commandService.GetArgumentIndexAtOffset(source, caretOffset);

		if (arguments.Length <= argumentIndex || argumentIndex == -1)
			return [];

		string currentArgument = arguments[argumentIndex];
		var items = new List<CompletionItem>();

		if (FlagSyntaxRegex.IsMatch(currentArgument))
		{
			string mnemonicPrefix = currentArgument.Split('(')[1].Split(')')[0].Trim('.').Trim();

			foreach (string mnemonicConstant in _mnemonicCatalogService.GetAllFlags())
			{
				if (mnemonicConstant.StartsWith(mnemonicPrefix, StringComparison.OrdinalIgnoreCase))
					items.Add(CreateItem(mnemonicConstant, mnemonicConstant, CompletionItemKind.Constant));
			}
		}
		else if (currentArgument.Contains("ENABLED", StringComparison.OrdinalIgnoreCase) || currentArgument.Contains("DISABLED", StringComparison.OrdinalIgnoreCase))
		{
			items.Add(CreateItem("ENABLED", "ENABLED", CompletionItemKind.Constant));
			items.Add(CreateItem("DISABLED", "DISABLED", CompletionItemKind.Constant));
		}

		return SortAlphabetically(items);
	}

	private IReadOnlyList<CompletionItem> GetWordCompletionItems(string documentText, int caretOffset)
	{
		if (caretOffset <= 0 || caretOffset > documentText.Length)
			return [];

		string word = IdentifierOperations.GetWordEndingAt(documentText, caretOffset);

		if (string.IsNullOrEmpty(word)
			|| !_mnemonicCatalogService.GetAllFlags().Any(constant => constant.StartsWith(word, StringComparison.OrdinalIgnoreCase)))
			return [];

		var items = new List<CompletionItem>();

		foreach (string mnemonicConstant in _mnemonicCatalogService.GetAllFlags())
		{
			if (mnemonicConstant.StartsWith(word, StringComparison.OrdinalIgnoreCase))
				items.Add(CreateItem(mnemonicConstant, mnemonicConstant, CompletionItemKind.Constant));
		}

		return SortAlphabetically(items);
	}

	// The list is A-Z (the lower-cased sort text, so '_' comes before the letters), and the new-line list keeps
	// its groups (commands, sections, directives). The sort text is the one key of the unfiltered order and of the ties of a fuzzy ranking.
	private static List<CompletionItem> SortAlphabetically(List<CompletionItem> items)
		=> [.. items.Order(CompletionItem.SortTextComparer)];

	private static void AddItems(List<CompletionItem> items, IEnumerable<string> values, string suffix, CompletionItemKind kind)
	{
		foreach (string value in values)
			items.Add(CreateItem(value, value + suffix, kind));
	}

	private static CompletionItem CreateItem(string label, string insertText, CompletionItemKind kind)
		=> new(label)
		{
			InsertText = insertText,
			Kind = kind,
			Detail = GetDetail(kind),
			SortText = GetGroupRank(kind) + label.ToLowerInvariant()
		};

	private static string GetGroupRank(CompletionItemKind kind)
		=> kind == CompletionItemKind.Section ? "1" : kind == CompletionItemKind.Directive ? "2" : "0";

	private static string GetDetail(CompletionItemKind kind) => kind.Identifier switch
	{
		"OldCommand" => "Old Command",
		"NewCommand" => "New Command",
		"Constant" => "Constant",
		"Section" => "Section",
		"Directive" => "Directive",
		_ => kind.ToString()
	};
}
