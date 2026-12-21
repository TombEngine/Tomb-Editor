using TestSupport;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The measures of <see cref="GodFileScan"/> on sample sources, as the ratchets of Tomb Editor and WadTool use them: they count what they are written to count, so a ratchet
/// that reads a measure reads the size of the file and not an accident of its text.
/// </summary>
[TestClass]
public sealed class GodFileScanTests
{
    [TestMethod]
    [DataRow("", 0)]
    [DataRow("one", 1)]
    [DataRow("one\n", 1)]
    [DataRow("one\ntwo", 2)]
    [DataRow("one\r\ntwo\r\n", 2)]
    [DataRow("one\n\nthree\n", 3)]
    public void TheLinesAreCountedAsAnEditorShowsThem(string source, int expected)
    {
        Assert.AreEqual(expected, GodFileScan.CountLines(source), source.Replace("\r", "\\r").Replace("\n", "\\n"));
    }

    [TestMethod]
    [DataRow("class C { static C() { AddCommand(\"A\", \"a\", 0, null); AddCommand(\"B\", \"b\", 0, null); } }", 2)]
    [DataRow("class C { static C() { for (int i = 0; i < 10; i++) AddCommand(\"L\" + i, \"l\", 0, null); } }", 1)]
    [DataRow("class C { private static void AddCommand(string name) { } }", 0)]
    [DataRow("// AddCommand(\"A\")\nclass C { string S = \"AddCommand(\\\"B\\\")\"; }", 0)]
    [DataRow("class C { void M() { Other.AddCommand(\"A\"); _table.AddCommand(\"B\"); } }", 0)]
    [DataRow("#if DEBUG\nclass C { static C() { AddCommand(\"A\"); } }\n#endif", 1)]
    [DataRow("#if !DEBUG\nclass C { static C() { AddCommand(\"A\"); } }\n#endif", 0)]
    public void TheCallsOfAMethodAreTheCallsByItsPlainName(string source, int expected)
    {
        Assert.AreEqual(expected, GodFileScan.CountCalls(source, "AddCommand"), source);
    }

    [TestMethod]
    [DataRow("static class EditorActions { public static void A() { } private static void B() { } internal static int C() => 0; }", 3)]
    [DataRow("static class EditorActions { public static void A() { } public static void A(int x) { } }", 2)]
    [DataRow("static class EditorActions { public static void A() { void Local() { } Local(); } }", 1)]
    [DataRow("static class EditorActions { static int P => 0; const int K = 1; enum E { X } }", 0)]
    [DataRow("static class EditorActions { class Nested { void N() { } } public static void A() { } }", 1)]
    [DataRow("static class Other { public static void A() { } }", 0)]
    [DataRow("namespace N { public static class EditorActions { public static void A() { } } }", 1)]
    public void TheMethodsAreThoseThatTheClassDeclares(string source, int expected)
    {
        Assert.AreEqual(expected, GodFileScan.CountMethods(source, "EditorActions"), source);
    }

    [TestMethod]
    [DataRow("class WadToolClass { public class AEvent : IEditorEvent { } public class BEvent : IEditorEvent { } }", 2)]
    [DataRow("class WadToolClass { struct S { } enum E { X } interface I { } record R; delegate void D(); }", 5)]
    [DataRow("class WadToolClass { class Outer { class Inner { } } void M() { } int P => 0; }", 1)]
    [DataRow("partial class WadToolClass { class A { } }\npartial class WadToolClass { class B { } }", 2)]
    [DataRow("class Other { class A { } } class WadToolClass { }", 0)]
    [DataRow("// class WadToolClass { class A { } }\nclass C { }", 0)]
    public void TheNestedTypesAreThoseThatTheClassDeclaresInItself(string source, int expected)
    {
        Assert.AreEqual(expected, GodFileScan.CountNestedTypes(source, "WadToolClass"), source);
    }
}
