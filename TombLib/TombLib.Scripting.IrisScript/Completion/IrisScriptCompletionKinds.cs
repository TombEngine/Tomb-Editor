using Nickelony.CodeKit.LanguageFeatures.Completion;

namespace TombLib.Scripting.IrisScript.Completion;

/// <summary>
/// Defines the IrisScript-specific completion kinds layered on top of the shared
/// <see cref="CompletionItemKind"/> well-known set.
/// </summary>
public static class IrisScriptCompletionKinds
{
	/// <summary>
	/// Identifies a classic (TR4/TRNG) command completion item.
	/// </summary>
	public static readonly CompletionItemKind OldCommand = CompletionItemKind.CreateCustom("OldCommand");

	/// <summary>
	/// Identifies a new-style (TRNG) command completion item.
	/// </summary>
	public static readonly CompletionItemKind NewCommand = CompletionItemKind.CreateCustom("NewCommand");
}
