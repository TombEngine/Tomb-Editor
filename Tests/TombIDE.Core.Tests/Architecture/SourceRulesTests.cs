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
	[DataRow("using System.Drawing;", "System.Drawing")]
	[DataRow("using System.Drawing.Imaging;", "System.Drawing.Imaging")]
	[DataRow("class C { System.Drawing.Color C1; }", "System.Drawing.Color")]
	[DataRow("class C { void M() => System.Drawing.ColorTranslator.FromHtml(\"White\"); }", "System.Drawing.ColorTranslator.FromHtml")]
	[DataRow("class C { global::System.Drawing.Bitmap B; }", "System.Drawing.Bitmap")]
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
	[DataRow("// using System.Drawing;\nclass C { }")]
	[DataRow("class C { Other.System.Drawing.Thing T; }")]
	[DataRow("class C { string S = \"System.Drawing.Color\"; }")]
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

	[TestMethod]
	[DataRow("class C { bool M(E e) { if (e.Family == Kind.Classic) { } return false; } }", "the family of an engine")]
	[DataRow("class C { bool M(E e) { if (e.Trx is not null) { } return false; } }", "the TRX identity of an engine")]
	[DataRow("class C { bool M(E e) => e.Family is EngineFamily.Trx; }", "the family type")]
	[DataRow("class C { bool M(object o) => o is TrxIdentity; }", "the TRX identity type")]
	[DataRow("class C { int M(E e) => e.Family switch { _ => 1 }; }", "a switch on the family")]
	public void TheKindOfEngineIsAnEngineToo(string source, string why)
	{
		Assert.IsTrue(SourceScanner.FindEngineBranching(source).Count > 0, why);
	}

	[TestMethod]
	[DataRow("class C { bool M(P p, string other) => p.Engine == other; }", "the engine of a project compared with a variable")]
	[DataRow("class C { bool M(P p, string other) => other == p.Document.Engine; }", "a variable compared with the engine of a document")]
	[DataRow("class C { bool M(P p, string other) => p.Document.Engine != other; }", "!=")]
	[DataRow("class C { bool M(Q q, string other) => q.Engine == other; }", "the engine of a detection")]
	[DataRow("class C { bool M(E engine, string other) { if (engine.Id == other) { } return false; } }", "the id of an engine compared with a variable")]
	[DataRow("class C { bool M(P p, string other) => p.Engine.Id == other; }", "the id of the engine of a project")]
	[DataRow("class C { bool M(P p, string other) => p?.Engine == other; }", "through ?.")]
	[DataRow("class C { bool M(P p, string other) => (string)p.Engine == other; }", "through a cast")]
	[DataRow("class C { bool M(P p, string other) => p.Engine!.ToLowerInvariant() == other; }", "through ! and ToLowerInvariant")]
	[DataRow("class C { bool M(string engineId, string other) => engineId == other; }", "a variable that is named like an id")]
	[DataRow("class C { bool M(P p, string x) { var id = p.Engine; return id == x; } }", "a local that is assigned the engine")]
	[DataRow("class C { bool M(P p, string x) { var id = p.Engine; var again = id; return again == x; } }", "a local that is assigned a local that holds the engine")]
	[DataRow("class C { bool M(P p, string x) { string id; id = p.Document.Engine; return x != id; } }", "a local that is assigned later")]
	[DataRow("class C { bool M(P p, string x) { if (p.Engine is { } id) return id == x; return false; } }", "the variable of a pattern that tests the engine")]
	[DataRow("class C { string _id; C(P p) { _id = p.Engine; } bool M(string x) => _id == x; }", "a field that is assigned in a constructor")]
	[DataRow("class C { string _id; C(P p) { this._id = p.Engine; } bool M(string x) => this._id == x; }", "a field that is assigned through this")]
	[DataRow("class C { string Id { get; } = p.Engine; bool M(string x) => Id == x; }", "a property with an initializer")]
	public void AComparisonOfAnEngineWithAVariableIsFound(string source, string why)
	{
		Assert.IsTrue(SourceScanner.FindEngineBranching(source).Count > 0, why + ": " + source);
	}

	[TestMethod]
	[DataRow("class C { bool M(P p, string x) => string.Equals(p.Engine, x); }", "string.Equals")]
	[DataRow("class C { bool M(P p, string x) => string.Equals(x, p.Document.Engine, StringComparison.Ordinal); }", "string.Equals with a comparison")]
	[DataRow("class C { bool M(P p, string x) => String.Equals(p.Engine, x); }", "String.Equals")]
	[DataRow("class C { bool M(P p, string x) => p.Engine.Equals(x); }", "Equals on the engine")]
	[DataRow("class C { bool M(P p, string x) => x.Equals(p.Engine); }", "Equals with the engine as the argument")]
	[DataRow("class C { bool M(P p) => p.Engine.StartsWith(\"t\"); }", "StartsWith")]
	[DataRow("class C { bool M(P p) => p.Engine.EndsWith(\"x\"); }", "EndsWith")]
	[DataRow("class C { bool M(P p, string x) => p.Engine.Contains(x); }", "Contains on the engine")]
	[DataRow("class C { bool M(P p, string[] ids) => ids.Contains(p.Engine); }", "Contains with the engine as the argument")]
	[DataRow("class C { bool M(P p, string[] ids) => Array.IndexOf(ids, p.Engine) >= 0; }", "IndexOf")]
	[DataRow("class C { bool M(E engine, string x) => engine.Id.CompareTo(x) == 0; }", "CompareTo on an id")]
	public void AnEngineThatIsPassedToAStringComparisonIsFound(string source, string why)
	{
		Assert.IsTrue(SourceScanner.FindEngineBranching(source).Count > 0, why + ": " + source);
	}

	[TestMethod]
	[DataRow("class C { int M(P p) { switch (p.Engine) { default: return 0; } } }", "a switch statement on the engine")]
	[DataRow("class C { int M(P p) => p.Engine switch { _ => 1 }; }", "a switch expression on the engine")]
	[DataRow("class C { int M(E engine) => engine.Id switch { _ => 1 }; }", "a switch expression on an id")]
	[DataRow("class C { bool M(P p) => p.Engine is \"ten\"; }", "an is test against a literal")]
	[DataRow("class C { bool M(P p) => p.Engine is Names.Ten; }", "an is test against a constant")]
	[DataRow("class C { bool M(P p) => p.Engine is not Names.Ten; }", "a negated is test against a constant")]
	[DataRow("class C { bool M(P p, D d) => d[p.Engine] > 0; }", "a dictionary that is read by the engine")]
	[DataRow("class C { void M(P p, D d) { d[p.Engine] = 1; } }", "a dictionary that is written by the engine")]
	[DataRow("class C { bool M(P p, D d) => d.ContainsKey(p.Engine); }", "ContainsKey")]
	[DataRow("class C { bool M(E engine, D d) => d.TryGetValue(engine.Id, out var v); }", "TryGetValue")]
	[DataRow("class C { bool M(P p, D d) => d?[p.Engine] is not null; }", "a dictionary that is read through ?.")]
	public void ASwitchATestAndALookupOnAnEngineAreFound(string source, string why)
	{
		Assert.IsTrue(SourceScanner.FindEngineBranching(source).Count > 0, why + ": " + source);
	}

	[TestMethod]
	[DataRow("class C { bool M(P p) => p.Engine == null; }")]
	[DataRow("class C { bool M(P p) => null != p.Engine; }")]
	[DataRow("class C { bool M(Q q) => q.Engine is null; }")]
	[DataRow("class C { bool M(Q q) => q.Engine is not null; }")]
	[DataRow("class C { bool M(Q q) => q.Engine is { } id; }")]
	[DataRow("class C { string M(Q q) => q.Engine is { } id ? id : \"none\"; }")]
	[DataRow("class C { bool M(Q q) { return q.Engine is { } id && Use(id); } }")]
	[DataRow("class C { bool Equals(D other) => Name == other.Name && Engine == other.Engine; }")]
	[DataRow("class C { bool M(P a, P b) => a.Engine != b.Engine; }")]
	[DataRow("class C { bool M(P a, P b) => string.Equals(a.Engine, b.Engine, StringComparison.Ordinal); }")]
	[DataRow("class C { bool M(P a, P b) => a.Engine.Equals(b.Engine); }")]
	[DataRow("class C { bool M(string name) => name == ProjectFolderNames.Engine; }")]
	[DataRow("class C { bool M(string name) => string.Equals(name, ProjectFolderNames.Engine, StringComparison.OrdinalIgnoreCase); }")]
	[DataRow("class C { bool M(string name) { if (!Directory.Exists(Path.Combine(name, ProjectFolderNames.Engine))) return false; return true; } }")]
	[DataRow("class C { bool M(P p) { if (p.Engine.Features.Plugins) return true; return false; } }")]
	[DataRow("class C { bool M(P p) => p.Engine.Script.FixedFolder is { } folder && folder.Length > 0; }")]
	[DataRow("class C { bool M(P p) => p.Engine.Script.AllowsCustomFolder; }")]
	[DataRow("class C { E M(P p) => catalog.Get(p.Engine); }")]
	[DataRow("class C { bool M(P p) => catalog.TryGet(p.Document.Engine, out var e); }")]
	[DataRow("class C { E M(P p) { var id = p.Engine; return catalog.Get(id); } }")]
	[DataRow("class C { string M(E engine) { var id = engine.Id; return id; } }")]
	[DataRow("class C { bool M(string levelId, string other) => levelId == other; }")]
	[DataRow("class C { bool M(string id, string other) => id == other; }")]
	[DataRow("class C { bool M(string[] names, string x) => names.Contains(x); }")]
	[DataRow("class C { bool M(string name) => name.StartsWith(\"Level\"); }")]
	[DataRow("class C { bool M(P p, string x) { var name = p.Name; return name == x; } }")]
	[DataRow("class C { bool M(P p, string x) { var a = p.Engine; var b = 1; return b == 2; } }")]
	[DataRow("class C { bool M(P p, string x) { var a = p.Engine; } bool N(string a, string x) => a == x; }")]
	[DataRow("class C { int M(D d, string name) => d[name]; }")]
	public void AnEngineThatIsReadNotCompared_OrComparedWithNothing_IsNotFound(string source)
	{
		Assert.AreEqual(0, SourceScanner.FindEngineBranching(source).Count, source);
	}

	[TestMethod]
	[DataRow("class C { void M(P p) { p.Engine = EngineIds.Ten; } }", "EngineIds.Ten")]
	[DataRow("class C { void M() { Use(EngineIds.Ten); } }", "EngineIds.Ten")]
	[DataRow("class C { void M() { var all = EngineIds.All; } }", "EngineIds.All")]
	[DataRow("class C { void M() { Use(Engines.EngineIds.Tr1x); } }", "Engines.EngineIds.Tr1x")]
	[DataRow("class C { void M() { Use(global::TombIDE.Core.Engines.EngineIds.Ten); } }", "global::TombIDE.Core.Engines.EngineIds.Ten")]
	[DataRow("class C { System.Type M() => typeof(EngineIds); }", "EngineIds")]
	[DataRow("class C { string M() => nameof(EngineIds); }", "EngineIds")]
	[DataRow("class C { D M() => new() { [EngineIds.Ten] = 1 }; }", "EngineIds.Ten")]
	[DataRow("class C { string[] M() => [EngineIds.Ten, EngineIds.Trle]; }", "EngineIds.Ten")]
	[DataRow("class C { E M(Catalog catalog) => catalog.Select(EngineIds.Ten); }", "EngineIds.Ten")]
	[DataRow("class C { E M(Catalog catalog) => catalog.Get(Other(EngineIds.Ten)); }", "EngineIds.Ten")]
	[DataRow("using static TombIDE.Core.Engines.EngineIds;\nclass C { }", "using static EngineIds")]
	[DataRow("using static EngineIds;\nclass C { }", "using static EngineIds")]
	public void AnEngineIdThatIsNotTheArgumentOfTheCatalogIsFound(string source, string expectedPart)
	{
		string[] findings = [.. SourceScanner.FindEngineIdUses(source)];

		Assert.IsTrue(findings.Any(finding => finding.Contains(expectedPart, StringComparison.Ordinal)), source + " -> " + string.Join(" | ", findings));
	}

	[TestMethod]
	[DataRow("class C { D M() => new() { [\"ten\"] = 1 }; }")]
	[DataRow("class C { D M() => new() { { \"tr1x\", 1 } }; }")]
	[DataRow("class C { HashSet<string> M() => new() { \"trle\" }; }")]
	[DataRow("class C { string[] M() => new[] { \"tr2x\" }; }")]
	[DataRow("class C { string[] M() => [\"tr3x\"]; }")]
	[DataRow("class C { string[] M() => new string[] { \"tr2main\" }; }")]
	[DataRow("class C { int M(D d) => d[\"tomb3\"]; }")]
	public void AnEngineIdLiteralThatIsAnElementOrAKeyIsFound(string source)
	{
		Assert.AreEqual(1, SourceScanner.FindEngineIdUses(source).Count, source);
	}

	[TestMethod]
	[DataRow("class C { E M(Catalog catalog) => catalog.Get(EngineIds.Ten); }")]
	[DataRow("class C { bool M(Catalog catalog) => catalog.TryGet(EngineIds.Tr1x, out var e); }")]
	[DataRow("class C { bool M(Catalog catalog) => catalog.TryGet(Engines.EngineIds.Tr1x, out var e); }")]
	[DataRow("class C { E M(Catalog catalog) => catalog?.Get(EngineIds.Ten); }")]
	[DataRow("class C { E M(Catalog catalog) => Get(EngineIds.Ten); }")]
	[DataRow("class C { E M(Catalog catalog) => catalog.Get(\"ten\"); }")]
	[DataRow("using TombIDE.Core.Engines;\nclass C { }")]
	[DataRow("using EngineIds = TombIDE.Fixtures.EngineIds;\nclass C { }")]
	[DataRow("// EngineIds.Ten\nclass C { }")]
	[DataRow("class C { string S = \"EngineIds.Ten\"; }")]
	[DataRow("class C { string S = \"ten\"; }")]
	[DataRow("class C { void M() { Log(\"tr1x\"); } }")]
	[DataRow("class C { string[] M() => [\"tenant\", \"a\"]; }")]
	[DataRow("class C { int M(D d, string x) => d[x]; }")]
	public void TheCatalogLookupsAndUnrelatedNamesAreNotEngineIdUses(string source)
	{
		Assert.AreEqual(0, SourceScanner.FindEngineIdUses(source).Count, source);
	}

	[TestMethod]
	public void AnEngineIdUseNamesItsLine()
	{
		string source = "class C\n{\n\tvoid M(P p)\n\t{\n\t\tp.Engine = EngineIds.Ten;\n\t}\n}\n";

		CollectionAssert.AreEqual(new[] { "line 5: EngineIds.Ten" }, SourceScanner.FindEngineIdUses(source).ToArray());
	}

	[TestMethod]
	[DataRow("class C { static Project s_current; }", "the static field s_current holds a project or a session (Project)")]
	[DataRow("class C { public static int Count; }", "the static field Count is not readonly")]
	[DataRow("class C { public static string Current { get; set; } }", "the static property Current has a setter")]
	[DataRow("class C { public static string Name { get; private set; } }", "the static property Name has a setter")]
	[DataRow("class C { public static Project Current { get; set; } }", "the static property Current holds a project or a session (Project)")]
	[DataRow("class C { static readonly Dictionary<string, int> s_open = new(); }", "the static field s_open holds mutable state (Dictionary)")]
	[DataRow("class C { static readonly Dictionary<string, int> s_open = new Dictionary<string, int>(); }", "the static field s_open holds mutable state (Dictionary)")]
	[DataRow("class C { static readonly ConcurrentDictionary<string, int> s_open = new() { [\"a\"] = 1 }; }", "the static field s_open holds mutable state (ConcurrentDictionary)")]
	[DataRow("class C { static readonly List<int> s_items = []; }", "the static field s_items holds mutable state (List)")]
	[DataRow("class C { public static readonly HashSet<int> Items; }", "the static field Items holds mutable state (HashSet)")]
	[DataRow("class C { static readonly AsyncLocal<string> s_scope = new(); }", "the static field s_scope holds mutable state (AsyncLocal)")]
	[DataRow("class C { [ThreadStatic] static readonly string t_name = \"x\"; }", "the static field t_name is thread-static")]
	[DataRow("class C { public static ProjectSession Front { get; } = new(); }", "the static property Front holds a project or a session (ProjectSession)")]
	[DataRow("class C { static readonly Project? s_only = null; }", "the static field s_only holds a project or a session (Project)")]
	[DataRow("class C { public static string CurrentProject { get; } = \"\"; }", "the static property CurrentProject is a global current-project accessor")]
	[DataRow("class C { static readonly string s_activeSession = \"\"; }", "the static field s_activeSession is a global current-project accessor")]
	[DataRow("class C { public static string GetSelectedProject() => \"\"; }", "the static method GetSelectedProject is a global current-project accessor")]
	public void StaticProjectOrSessionStateIsFound(string source, string expectedWhat)
	{
		string[] findings = [.. SourceScanner.FindAmbientProjectState(source)];

		Assert.AreEqual(1, findings.Length, string.Join(" | ", findings));
		StringAssert.EndsWith(findings[0], expectedWhat);
	}

	[TestMethod]
	[DataRow("class C { static readonly Logger s_logger = LogManager.GetCurrentClassLogger(); }")]
	[DataRow("class C { public static EngineCatalog BuiltIn { get; } = new(); }")]
	[DataRow("class C { const string Name = \"x\"; static readonly string[] s_names = [\"a\"]; }")]
	[DataRow("class C { public static readonly IReadOnlyList<int> All = [1]; }")]
	[DataRow("class C { static readonly Dictionary<string, int> s_ids = new(StringComparer.Ordinal) { [\"a\"] = 1 }; }")]
	[DataRow("class C { static readonly List<int> s_known = [1, 2]; }")]
	[DataRow("class C { private Project _project; public Project Project => _project; }")]
	[DataRow("class C { private ProjectSession? _frontSession; public ProjectSession? FrontSession { get; set; } }")]
	[DataRow("class C { public static ProjectOpenResult Open(string path) => null; public static BuildRequest ForProject(Project project) => null; }")]
	[DataRow("class C { public static bool IsProjectFile(string path) => true; static string SessionFolder(string root) => root; }")]
	public void StaticHelpersAndInstanceStateAreNotFindings(string source)
	{
		CollectionAssert.AreEqual(Array.Empty<string>(), SourceScanner.FindAmbientProjectState(source).ToArray());
	}
}
