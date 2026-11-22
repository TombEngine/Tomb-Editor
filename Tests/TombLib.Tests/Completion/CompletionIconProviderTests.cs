using Nickelony.CodeKit.LanguageFeatures.Completion;
using TombLib.Scripting.ClassicScript.Completion;
using TombLib.Scripting.UI.ClassicScript.Completion;
using System.Windows;
using TombLib.Scripting.UI.TRX.Completion;

namespace TombLib.Tests;

/// <summary>
/// The completion icons are WPF resources of <c>TombLib.Scripting.UI</c> addressed by pack URIs; a wrong assembly or folder in a
/// URI yields no image without an error, so each icon is asked for.
/// </summary>
[TestClass]
public class CompletionIconProviderTests
{
	// Touching Application registers the pack URI scheme, which the studio has through its WPF host.
	private static void RegisterPackScheme()
		=> _ = Application.Current;

	private static CompletionItem CreateItem(CompletionItemKind kind)
		=> new("item") { InsertText = "item", Kind = kind };

	[TestMethod]
	public void ClassicScript_EveryKindHasItsImage()
	{
		WPFTestHelper.RunInSta(() =>
		{
			RegisterPackScheme();

			CompletionItemKind[] kinds =
			[
				CompletionItemKind.Section,
				ClassicScriptCompletionKinds.OldCommand,
				ClassicScriptCompletionKinds.NewCommand,
				CompletionItemKind.Directive,
				CompletionItemKind.Generic
			];

			foreach (CompletionItemKind kind in kinds)
				Assert.IsNotNull(ClassicScriptCompletionIconProvider.GetImage(CreateItem(kind)), kind.Identifier);
		});
	}

	[TestMethod]
	public void Trx_EveryKindHasItsImage()
	{
		WPFTestHelper.RunInSta(() =>
		{
			RegisterPackScheme();

			foreach (CompletionItemKind kind in new[] { CompletionItemKind.Array, CompletionItemKind.Property, CompletionItemKind.Constant })
				Assert.IsNotNull(TRXCompletionIconProvider.GetImage(CreateItem(kind)), kind.Identifier);
		});
	}
}
