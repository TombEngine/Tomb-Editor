using TombLib.Scripting.Tests.Architecture;

namespace TombIDE.Core.Tests.Architecture;

/// <summary>
/// The source rules of <see cref="NewProjectsArchitectureTests"/> on sample sources: they must find what they are written to find. The new projects are empty
/// today, so these tests are what shows that the rules will bite once Core has code.
/// </summary>
[TestClass]
public class SourceRulesTests
{
	[TestMethod]
	[DataRow("using System.Windows;", "System.Windows")]
	[DataRow("using System.Windows.Controls;", "System.Windows.Controls")]
	[DataRow("using System.Windows.Media;", "System.Windows.Media")]
	[DataRow("using System.Windows.Threading;", "System.Windows.Threading")]
	[DataRow("using System.Windows.Data;", "System.Windows.Data")]
	[DataRow("using System.Windows.Markup;", "System.Windows.Markup")]
	[DataRow("using System.Windows.Interop;", "System.Windows.Interop")]
	[DataRow("using System.Windows.Forms;", "System.Windows.Forms")]
	[DataRow("using System.Xaml;", "System.Xaml")]
	[DataRow("using DarkUI.Controls;", "DarkUI.Controls")]
	[DataRow("using TombLib.Forms;", "TombLib.Forms")]
	[DataRow("using TombLib.WPF.Services;", "TombLib.WPF.Services")]
	[DataRow("class C { System.Windows.Visibility V; }", "System.Windows.Visibility")]
	[DataRow("class C { void M() => System.Windows.MessageBox.Show(\"x\"); }", "System.Windows.MessageBox.Show")]
	[DataRow("class C { global::System.Windows.Application A; }", "System.Windows.Application")]
	[DataRow("class C { System.Windows.Input.Key K; }", "System.Windows.Input.Key")]
	[DataRow("class C { System.Windows.Threading.Dispatcher D; }", "System.Windows.Threading.Dispatcher")]
	public void AUseOfAUiFrameworkNamespaceIsFound(string source, string expectedName)
	{
		CollectionAssert.AreEqual(new[] { expectedName }, SourceScanner.FindUiFrameworkUses(source).ToArray());
	}

	[TestMethod]
	[DataRow("using System.Windows.Input;")]
	[DataRow("class C { System.Windows.Input.ICommand Run { get; } }")]
	[DataRow("using System;\nusing System.Collections.Generic;\nusing CommunityToolkit.Mvvm.Input;")]
	[DataRow("// using System.Windows.Forms;\nclass C { }")]
	[DataRow("class C { string S = \"System.Windows.Forms\"; }")]
	[DataRow("class C { Other.System.Windows.Thing T; }")]
	[DataRow("namespace TombIDE.Presentation.Windows { class Windows { } }")]
	public void ICommandAndUnrelatedNamesAreNotFindings(string source)
	{
		Assert.AreEqual(0, SourceScanner.FindUiFrameworkUses(source).Count);
	}

	[TestMethod]
	[DataRow("using TombIDE.Shared.NewStructure;", "TombIDE.Shared.NewStructure")]
	[DataRow("using TombIDE.ProjectMaster.Services.Level.Rename;", "TombIDE.ProjectMaster.Services.Level.Rename")]
	[DataRow("using TombIDE.Forms;", "TombIDE.Forms")]
	[DataRow("using TombIDE.Controls;", "TombIDE.Controls")]
	[DataRow("using TombIDE.Hosting;", "TombIDE.Hosting")]
	[DataRow("class C { TombIDE.Shared.IDE I; }", "TombIDE.Shared.IDE")]
	public void AUseOfALegacyTombIdeNamespaceIsFound(string source, string expectedName)
	{
		CollectionAssert.AreEqual(new[] { expectedName }, SourceScanner.FindLegacyTombIdeUses(source).ToArray());
	}

	[TestMethod]
	[DataRow("using TombIDE.Core.Engines;")]
	[DataRow("using TombIDE.Presentation.StartPage;")]
	[DataRow("using TombIDE.ScriptingStudio.Hosting;")]
	[DataRow("// using TombIDE.Shared;\nclass C { }")]
	[DataRow("class C { string S = \"TombIDE.Shared\"; }")]
	public void TheNewNamespacesAreNotFindings(string source)
	{
		Assert.AreEqual(0, SourceScanner.FindLegacyTombIdeUses(source).Count);
	}

	[TestMethod]
	[DataRow("class C { void M(object g) { if (g == TRVersion.Game.TR4) { } } }")]
	[DataRow("class C { void M(P p) { if (p.GameVersion is TRVersion.Game.TombEngine) { } } }")]
	[DataRow("class C { int M(P p) => p.GameVersion switch { _ => 1 }; }")]
	[DataRow("class C { int M(string id) { switch (id) { case \"ten\": return 1; default: return 0; } } }")]
	[DataRow("class C { int M(string id) => id switch { \"tr2main\" => 1, _ => 0 }; }")]
	[DataRow("class C { bool M(string id) => id == \"trng\"; }")]
	[DataRow("class C { bool M(string id) => id != \"TR1X\"; }")]
	[DataRow("class C { bool M(E e) => e.Id is EngineIds.Ten; }")]
	[DataRow("class C { void M(E e) { while (e.Id == EngineId.Trle) { } } }")]
	[DataRow("class C { int M(E e) => e.Id == EngineIds.Tomb3 ? 1 : 2; }")]
	[DataRow("class C { int M(E e) { switch (e.Id) { case EngineIds.Ten: return 1; } return 0; } }")]
	[DataRow("class C { int M(E e) => e.Kind switch { Kind.A when e.Id == EngineIds.Ten => 1, _ => 0 }; }")]
	public void ADecisionThatNamesAnEngineIsFound(string source)
	{
		Assert.IsTrue(SourceScanner.FindEngineBranching(source).Count > 0, source);
	}

	[TestMethod]
	[DataRow("class C { void M(E e) { if (e.Features.Plugins) { } } }")]
	[DataRow("class C { void M(bool b) { if (b) Use(EngineIds.Ten); } }")]
	[DataRow("class C { E M() => Catalog.Get(EngineIds.Ten); }")]
	[DataRow("class C { string M(E e) { return e.Id; } }")]
	[DataRow("class C { void M(string s) { if (s == \"tenant\") { } } }")]
	[DataRow("class C { int M(string s) => s switch { \"a\" => 1, _ => 0 }; }")]
	[DataRow("// if (g == TRVersion.Game.TR4) { }\nclass C { }")]
	[DataRow("class C { string S = \"if (id == \\\"ten\\\")\"; }")]
	public void AnEngineThatIsOnlyNamedNotDecidedOnIsNotFound(string source)
	{
		Assert.AreEqual(0, SourceScanner.FindEngineBranching(source).Count, source);
	}

	[TestMethod]
	public void AFindingNamesTheLineOfTheDecision()
	{
		string source = "class C\n{\n\tvoid M(E e)\n\t{\n\t\tif (e.Id == EngineIds.Ten)\n\t\t{ }\n\t}\n}\n";

		CollectionAssert.AreEqual(new[] { "line 5: IfStatement", "line 5: EqualsExpression" }, SourceScanner.FindEngineBranching(source).ToArray());
	}
}
