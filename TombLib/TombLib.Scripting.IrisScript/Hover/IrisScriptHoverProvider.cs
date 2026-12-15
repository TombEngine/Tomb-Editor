using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.Text;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.IrisScript.Mnemonics;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.IrisScript.Types;

namespace TombLib.Scripting.IrisScript.Hover;

/// <summary>
/// Resolves hover information for IrisScript words.
/// </summary>
public sealed class IrisScriptHoverProvider : IHoverProvider
{
	private readonly IIrisScriptLineService _lineService;
	private readonly IIrisScriptCommandService _commandService;
	private readonly IrisScriptMnemonicCatalogService _mnemonicCatalogService;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptHoverProvider"/> class.
	/// </summary>
	/// <param name="lineService">The line service used to identify hovered words.</param>
	/// <param name="commandService">The command service used to resolve command hover content.</param>
	/// <param name="mnemonicCatalogService">The mnemonic catalog service used to resolve mnemonic hover content.</param>
	public IrisScriptHoverProvider(
		IIrisScriptLineService lineService,
		IIrisScriptCommandService commandService,
		IrisScriptMnemonicCatalogService mnemonicCatalogService)
	{
		_lineService = lineService;
		_commandService = commandService;
		_mnemonicCatalogService = mnemonicCatalogService;
	}

	/// <inheritdoc/>
	public Task<HoverInformation?> GetHoverAsync(HoverRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(GetHoverInfo(request));
	}

	/// <summary>
	/// Gets the hover information for the given request.
	/// </summary>
	/// <param name="request">The hover request.</param>
	/// <returns>The hover information, or <c>null</c> when the hovered word is not a known symbol.</returns>
	public HoverInformation? GetHoverInfo(HoverRequest request)
	{
		var source = new StringTextSnapshot(request.DocumentText);

		return TryGetHoverWord(source, request.HoveredOffset, out string hoveredWord, out WordType type)
			? CreateHoverInfo(source, request.HoveredOffset, hoveredWord, type)
			: null;
	}

	private bool TryGetHoverWord(ITextSnapshot source, int hoveredOffset, out string hoveredWord, out WordType type)
	{
		string? word = _lineService.GetWordAtOffset(source, hoveredOffset);
		type = _lineService.GetWordTypeAtOffset(source, hoveredOffset);

		if (type == WordType.MnemonicConstant && !_mnemonicCatalogService.ContainsFlag(word))
			type = WordType.Unknown;

		if (type == WordType.Unknown && int.TryParse(word, out _))
			type = WordType.Decimal;

		if (word is not null && word.StartsWith('#'))
		{
			type = WordType.Directive;
			word = word.Split(' ')[0];
		}

		hoveredWord = word ?? string.Empty;
		return hoveredWord.Length > 0 && type != WordType.Unknown;
	}

	private HoverInformation? CreateHoverInfo(ITextSnapshot source, int hoveredOffset, string hoveredWord, WordType type)
	{
		if (type is WordType.MnemonicConstant or WordType.Hexadecimal or WordType.Decimal)
			return CreateConstantHoverInfo(source, hoveredOffset, hoveredWord, type);

		return new HoverInformation($"The \"{hoveredWord}\" {type}.")
		{
			SymbolName = hoveredWord,
			DefinitionDiscriminator = GetDefinitionDiscriminator(type)
		};
	}

	private static DefinitionDiscriminator? GetDefinitionDiscriminator(WordType type)
		=> type == WordType.Header ? new IrisScriptObjectDiscriminator(IrisScriptObjectType.Section) : null;

	private HoverInformation? CreateConstantHoverInfo(ITextSnapshot source, int hoveredOffset, string hoveredWord, WordType type)
	{
		string? currentFlagPrefix = _commandService.GetFlagPrefixOfCurrentArgument(source, hoveredOffset);

		if (currentFlagPrefix is null)
		{
			return type == WordType.MnemonicConstant
				? new HoverInformation($"The \"{hoveredWord}\" Constant.") { SymbolName = hoveredWord }
				: null;
		}

		if (!TryGetMnemonicInfo(hoveredWord, type, currentFlagPrefix, out string flagName, out string hexValue, out string decimalValue))
			return null;

		string content = $"{flagName}\n{hexValue}\n{decimalValue}";

		// The symbol is the flag the value stands for, so the Script Catalog finds its entry without reading the text.
		return new HoverInformation(content) { SymbolName = flagName };
	}

	private bool TryGetMnemonicInfo(string hoveredWord, WordType type, string currentFlagPrefix, out string flagName, out string hexValue, out string decimalValue)
	{
		flagName = string.Empty;
		hexValue = string.Empty;
		decimalValue = string.Empty;

		bool found = type switch
		{
			WordType.MnemonicConstant => TryResolveConstantByName(hoveredWord, out flagName),
			WordType.Hexadecimal => _mnemonicCatalogService.TryResolveFlagByValue(hoveredWord, true, currentFlagPrefix, out flagName),
			WordType.Decimal => _mnemonicCatalogService.TryResolveFlagByValue(hoveredWord, false, currentFlagPrefix, out flagName),
			_ => false
		};

		if (!found)
			return false;

		if (!_mnemonicCatalogService.TryGetEntry(flagName, out IrisScriptMnemonicEntry entry))
			return false;

		hexValue = entry.HexValue;
		decimalValue = entry.DecimalValue;
		return true;
	}

	// A constant is found by its name, as the lookup of WinForms did (a number is the question of a value, never of a name); the entry gives the name its own letter case.
	private bool TryResolveConstantByName(string name, out string flagName)
	{
		if (_mnemonicCatalogService.TryGetEntry(name, out IrisScriptMnemonicEntry entry))
		{
			flagName = entry.FlagName;
			return true;
		}

		flagName = string.Empty;
		return false;
	}
}
