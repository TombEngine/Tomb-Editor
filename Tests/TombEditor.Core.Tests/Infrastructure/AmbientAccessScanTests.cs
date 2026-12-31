using TestSupport;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The scans of <see cref="AmbientAccessScan"/> on sample sources, as the rules of Tomb Editor and WadTool use them: they find what they are written to find, whatever the
/// sources of the applications hold at the time, so a ratchet that reads a count of 0 reads it because there is nothing to find.
/// </summary>
[TestClass]
public sealed class AmbientAccessScanTests
{
    [TestMethod]
    [DataRow("class C { void M() { var h = DialogHost.Current; } }")]
    [DataRow("class C { void M() { DialogHost.Current = null; } }")]
    [DataRow("class C { DialogHost H => TombLib.WPF.Dialogs.DialogHost.Current; }")]
    [DataRow("class C { DialogHost H => global::TombLib.WPF.Dialogs.DialogHost.Current; }")]
    [DataRow("class C { void M() { DialogHost.Current.Close(null); } }")]
    [DataRow("class C { void M() { if (DialogHost.Current is { } host) { } } }")]
    [DataRow("#if DEBUG\nclass C { DialogHost H => DialogHost.Current; }\n#endif")]
    public void AUseOfAStaticMemberIsFound(string source)
    {
        Assert.AreEqual(1, AmbientAccessScan.FindMemberUses(source, "DialogHost", "Current").Count, source);
    }

    [TestMethod]
    [DataRow("// DialogHost.Current\nclass C { }")]
    [DataRow("/// <see cref=\"DialogHost.Current\"/>\nclass C { }")]
    [DataRow("class C { string S = \"DialogHost.Current\"; }")]
    [DataRow("class C { object M(Window w) => w.Current; }")]
    [DataRow("class C { object M(Other o) => o.DialogHost; }")]
    [DataRow("class DialogHost { public static DialogHost Current; DialogHost() { Current = this; } }")]
    [DataRow("#if !DEBUG\nclass C { DialogHost H => DialogHost.Current; }\n#endif")]
    public void AnythingElseIsNotAUseOfTheStaticMember(string source)
    {
        Assert.AreEqual(0, AmbientAccessScan.FindMemberUses(source, "DialogHost", "Current").Count, source);
    }

    [TestMethod]
    [DataRow("class C { private readonly ServiceLocator _locator; C(ServiceLocator locator) => _locator = locator; }", 2)]
    [DataRow("class C { object M(IServiceProvider p) => p.GetRequiredService<ServiceLocator>(); }", 1)]
    [DataRow("class C { object M() => new ServiceLocator(() => null); }", 1)]
    [DataRow("class C { TombLib.WPF.ServiceLocator A; }", 1)]
    [DataRow("public sealed class ServiceLocator { public ServiceLocator() { } }", 0)]
    [DataRow("/// <see cref=\"ServiceLocator\"/>\nclass C { string S = \"ServiceLocator\"; }", 0)]
    public void TheMentionsOfATypeAreCounted(string source, int expected)
    {
        Assert.AreEqual(expected, AmbientAccessScan.FindNames(source, "ServiceLocator").Count, source);
    }

    [TestMethod]
    [DataRow("class C { object M() => ServiceLocator.ResolveService<IMessageService>(); }", "ServiceLocator.ResolveService<IMessageService>")]
    [DataRow("class C { object M() => ServiceLocator.Current; }", "ServiceLocator.Current")]
    [DataRow("class C { object M() => TombLib.WPF.ServiceLocator.Current; }", "ServiceLocator")]
    public void AUseOfTheServiceLocatorIsFoundAndNamed(string source, string expected)
    {
        IReadOnlyList<string> findings = AmbientAccessScan.FindNames(source, "ServiceLocator");

        Assert.AreEqual(1, findings.Count, source);
        Assert.AreEqual("line 1: " + expected, findings[0]);
    }

    [TestMethod]
    [DataRow("class C { public static event Action Changed; }", "the static event Changed keeps its handlers")]
    [DataRow("class C { static int s_count; }", "the static field s_count is not readonly")]
    [DataRow("class C { public static Host Instance { get; set; } }", "the static property Instance has a setter")]
    [DataRow("class C { static readonly List<int> s_pending = []; }", "the static field s_pending holds mutable state (List)")]
    [DataRow("class C { static readonly ConcurrentDictionary<string, int> s_cache = new(); }", "the static field s_cache holds mutable state (ConcurrentDictionary)")]
    public void MutableStaticStateIsFound(string source, string expected)
    {
        IReadOnlyList<string> findings = AmbientAccessScan.FindMutableStaticState(source);

        CollectionAssert.AreEqual(new[] { "line 1: " + expected }, findings.ToArray());
    }

    [TestMethod]
    [DataRow("class C { const int Max = 4; static readonly object s_gate = new(); static readonly Logger s_logger = LogManager.GetCurrentClassLogger(); }")]
    [DataRow("class C { static readonly Dictionary<string, int> s_ids = new() { [\"a\"] = 1 }; static readonly string[] s_names = [\"a\"]; }")]
    [DataRow("class C { public static Host Current => s_host; event Action Changed; int _count; }")]
    public void ConstantsTablesAndInstanceStateAreNotMutableStaticState(string source)
    {
        Assert.AreEqual(0, AmbientAccessScan.FindMutableStaticState(source).Count, source);
    }

    [TestMethod]
    [DataRow("class C { C(WadToolClass tool) { tool.EditorEventRaised += OnEvent; } }", "line 1: tool.EditorEventRaised +=")]
    [DataRow("class C { void M() { _tool.EditorEventRaised += e => { }; } }", "line 1: _tool.EditorEventRaised +=")]
    [DataRow("class WadToolClass { void M() { EditorEventRaised += OnEvent; } }", "line 1: EditorEventRaised +=")]
    [DataRow("#if DEBUG\nclass C { void M() { _tool.EditorEventRaised += OnEvent; } }\n#endif", "line 2: _tool.EditorEventRaised +=")]
    public void ASubscriptionToTheEventIsFoundAndNamed(string source, string expected)
    {
        CollectionAssert.AreEqual(new[] { expected }, AmbientAccessScan.FindSubscriptions(source, "EditorEventRaised").ToArray(), source);
    }

    [TestMethod]
    [DataRow("class C { void M() { _tool.EditorEventRaised -= OnEvent; } }")]
    [DataRow("class C { void M() { _tool.OtherEvent += OnEvent; _count += 1; } }")]
    [DataRow("// _tool.EditorEventRaised += OnEvent;\nclass C { string S = \"_tool.EditorEventRaised += OnEvent;\"; }")]
    [DataRow("class C { void M() { _tool.EditorEventRaised?.Invoke(null); } }")]
    public void AnUnsubscriptionOrAnythingElseIsNotASubscription(string source)
    {
        Assert.AreEqual(0, AmbientAccessScan.FindSubscriptions(source, "EditorEventRaised").Count, source);
    }

    [TestMethod]
    [DataRow("class C { object M(IServiceProvider p) => p.GetRequiredService<IOther>(); }", "line 1: GetRequiredService<IOther>")]
    [DataRow("class C { object M(IServiceProvider? p) => p?.GetService<IOther>(); }", "line 1: GetService<IOther>")]
    [DataRow("class C { object M(IServiceProvider p) => p.GetRequiredService(typeof(IOther)); }", "line 1: GetRequiredService")]
    [DataRow("class C { object M() => GetRequiredService<IOther>(); }", "line 1: GetRequiredService<IOther>")]
    public void ACallOfANamedMethodIsFoundAndNamed(string source, string expected)
    {
        CollectionAssert.AreEqual(new[] { expected }, AmbientAccessScan.FindCalls(source, "GetRequiredService", "GetService").ToArray(), source);
    }

    [TestMethod]
    [DataRow("class C { object M(IServiceProvider p) => p.GetServices<IOther>(); }")]
    [DataRow("// p.GetService<IOther>()\nclass C { string S = \"p.GetService<IOther>()\"; }")]
    [DataRow("class C { object GetService() => null; }")]
    public void AnotherMethodOrADeclarationIsNotACallOfTheNamedMethod(string source)
    {
        Assert.AreEqual(0, AmbientAccessScan.FindCalls(source, "GetRequiredService", "GetService").Count, source);
    }

    [TestMethod]
    [DataRow("TombEditor/Program.cs", "TombEditor")]
    [DataRow("TombEditor/Rooms/RoomMoves.cs", "TombEditor/Rooms")]
    [DataRow("TombEditor/Features/Map2D/Panel2DMap.cs", "TombEditor/Features")]
    public void TheCeilingOfASourceIsTheOneOfItsTopFolder(string path, string expected)
    {
        Assert.AreEqual(expected, AmbientAccessScan.FolderOf(path));
    }

    [TestMethod]
    public void TheCountOfAFolderMustEqualItsCeiling()
    {
        // Every source has one finding or none, so the counts are the numbers of the files that name the marker.
        var rule = new AmbientAccessRule("Marker", "sources", "", static source => source.Contains("class LevelSessionHost ") || source.Contains("class LevelSessionHost:") ? ["line 1"] : []);
        int count = ProjectSources.SourcesOf(EditorProjects.Core).Sum(file => rule.Find(file.Source).Count);

        Assert.IsTrue(count > 0);

        AmbientAccessScan.AssertAtFolderCeilings(EditorProjects.Core, rule, new Dictionary<string, int> { ["TombEditor.Core/Sessions: Marker"] = count }, "Ratchet");

        Dictionary<string, int>[] wrong =
        [
            [],
            new() { ["TombEditor.Core/Sessions: Marker"] = count + 1 },
            new() { ["TombEditor.Core/Sessions: Marker"] = count, ["TombEditor.Core/Picks: Marker"] = 1 },
        ];

        foreach (Dictionary<string, int> ceilings in wrong)
            Assert.ThrowsException<AssertFailedException>(() => AmbientAccessScan.AssertAtFolderCeilings(EditorProjects.Core, rule, ceilings, "Ratchet"));
    }

    [TestMethod]
    public void TheStaticMemberIsTheOneThatIsNamed()
    {
        const string Source = "class C { void M() { var a = DialogHost.Current; var b = DialogHost.Show(null); var c = Theme.Current; } }";

        CollectionAssert.AreEqual(new[] { "line 1: DialogHost.Current" }, AmbientAccessScan.FindMemberUses(Source, "DialogHost", "Current").ToArray());
    }
}
