using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.Text.Diagnostics;

namespace TombIDE.ScriptingStudio.Icons;

/// <summary>
/// Picks the icon of the kind of an item: a completion item, a symbol of the outline or of a search.
/// </summary>
internal static class SymbolIcons
{
	/// <summary>
	/// Gets the icon of a completion item.
	/// </summary>
	/// <param name="kind">The kind of the item.</param>
	/// <returns>The icon.</returns>
	public static StudioIcon For(CompletionItemKind kind)
	{
		if (kind == CompletionItemKind.Method || kind == CompletionItemKind.Function || kind == CompletionItemKind.Constructor)
			return StudioIcon.Callable;

		if (kind == CompletionItemKind.Variable || kind == CompletionItemKind.Field || kind == CompletionItemKind.Property
			|| kind == CompletionItemKind.Parameter || kind == CompletionItemKind.Event)
		{
			return StudioIcon.Variable;
		}

		if (kind == CompletionItemKind.Constant || kind == CompletionItemKind.EnumMember || kind == CompletionItemKind.Value)
			return StudioIcon.Constant;

		if (kind == CompletionItemKind.Class || kind == CompletionItemKind.Struct || kind == CompletionItemKind.Interface
			|| kind == CompletionItemKind.Enum || kind == CompletionItemKind.TypeParameter)
		{
			return StudioIcon.Type;
		}

		if (kind == CompletionItemKind.Module || kind == CompletionItemKind.Namespace || kind == CompletionItemKind.File
			|| kind == CompletionItemKind.Folder || kind == CompletionItemKind.Section)
		{
			return StudioIcon.Module;
		}

		if (kind == CompletionItemKind.Keyword || kind == CompletionItemKind.Operator || kind == CompletionItemKind.Directive)
			return StudioIcon.Keyword;

		return kind == CompletionItemKind.Snippet ? StudioIcon.Snippet : StudioIcon.Text;
	}

	/// <summary>
	/// Gets the icon of the severity of a problem.
	/// </summary>
	/// <param name="severity">The severity.</param>
	/// <returns>The icon.</returns>
	public static StudioIcon For(DiagnosticSeverity severity)
		=> severity switch
		{
			DiagnosticSeverity.Error => StudioIcon.Error,
			DiagnosticSeverity.Warning => StudioIcon.Warning,
			DiagnosticSeverity.Information => StudioIcon.Information,
			_ => StudioIcon.Hint
		};

	/// <summary>
	/// Gets the icon of a symbol.
	/// </summary>
	/// <param name="kind">The kind of the symbol.</param>
	/// <returns>The icon.</returns>
	public static StudioIcon For(DocumentSymbolKind kind)
	{
		if (kind == DocumentSymbolKind.Method || kind == DocumentSymbolKind.Function || kind == DocumentSymbolKind.Constructor)
			return StudioIcon.Callable;

		if (kind == DocumentSymbolKind.Variable || kind == DocumentSymbolKind.Field || kind == DocumentSymbolKind.Property || kind == DocumentSymbolKind.Event)
			return StudioIcon.Variable;

		if (kind == DocumentSymbolKind.Constant || kind == DocumentSymbolKind.EnumMember)
			return StudioIcon.Constant;

		if (kind == DocumentSymbolKind.Class || kind == DocumentSymbolKind.Struct || kind == DocumentSymbolKind.Interface
			|| kind == DocumentSymbolKind.Enum || kind == DocumentSymbolKind.TypeParameter)
		{
			return StudioIcon.Type;
		}

		if (kind == DocumentSymbolKind.Module || kind == DocumentSymbolKind.Namespace || kind == DocumentSymbolKind.Package
			|| kind == DocumentSymbolKind.File || kind == DocumentSymbolKind.Section)
		{
			return StudioIcon.Module;
		}

		return kind == DocumentSymbolKind.Operator ? StudioIcon.Keyword : StudioIcon.Text;
	}
}
