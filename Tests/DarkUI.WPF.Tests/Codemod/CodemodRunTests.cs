using System.IO;
using System.Text;
using R8Codemod;

namespace DarkUI.WPF.Tests.Codemod;

/// <summary>The run of the codemod over a folder: the dry run, the write, the byte order mark and line breaks, and the files that it never touches.</summary>
[TestClass]
public class CodemodRunTests
{
    private static readonly byte[] s_bom = [0xEF, 0xBB, 0xBF];

    private string _root = string.Empty;

    [TestInitialize]
    public void CreateRoot()
    {
        _root = Path.Combine(Path.GetTempPath(), "r8codemod-" + Guid.NewGuid().ToString("N"));

        Write(RepositoryLayout.SolutionFile, string.Empty);
        Write("DarkUI/DarkUI.WPF/Theming/darkui-tokens.json", CodemodFixtures.TokensJson);
        Write("DarkUI/DarkUI.WPF/Defaults.cs", CodemodFixtures.DefaultsSource);
        Write("DarkUI/DarkUI.WPF/Dictionaries/Metrics.xaml", CodemodFixtures.MetricsXaml);
    }

    [TestCleanup]
    public void DeleteRoot()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, true);
    }

    [TestMethod]
    public void ADryRun_CountsAndWritesNothing()
    {
        byte[] original = WriteHost("TombEditor/A.xaml", true, CodemodFixtures.Window("<Border Background=\"{DynamicResource Brush_Background}\" />"));

        var report = CodemodRunner.Run(new CodemodOptions(_root, [_root], RewriteOptions.All, false));

        Assert.AreEqual(1, report.Files.Count);
        Assert.AreEqual(1, report.Files[0].Result.Edits.Count);
        Assert.IsTrue(report.Files[0].Changed);
        Assert.AreEqual("TE", report.Files[0].Project);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(Path.Combine(_root, "TombEditor/A.xaml")));
    }

    [TestMethod]
    public void AWrite_KeepsTheByteOrderMarkAndTheLineBreaks_AndASecondRunChangesNothing()
    {
        string text = CodemodFixtures.Window("<Border Background=\"{DynamicResource Brush_Background}\" Margin=\"{x:Static darkUI:Defaults.MediumThickness}\" />");

        WriteHost("TombEditor/A.xaml", true, text);
        WriteHost("WadTool/B.cs", false, "var a = \"Brush_Background\";\n");

        var first = CodemodRunner.Run(new CodemodOptions(_root, [_root], RewriteOptions.All, true));
        byte[] xaml = File.ReadAllBytes(Path.Combine(_root, "TombEditor/A.xaml"));
        byte[] code = File.ReadAllBytes(Path.Combine(_root, "WadTool/B.cs"));

        Assert.AreEqual(2, first.Files.Count(static file => file.Changed));
        CollectionAssert.AreEqual(s_bom, xaml[..3]);
        Assert.AreEqual(
            text.Replace("Brush_Background", "Brush_Surface", StringComparison.Ordinal)
                .Replace("{x:Static darkUI:Defaults.MediumThickness}", "{StaticResource Metric_MediumThickness}", StringComparison.Ordinal)
                .Replace("\r\n\t" + CodemodFixtures.DarkUiNamespace, string.Empty, StringComparison.Ordinal),
            new UTF8Encoding(false).GetString(xaml, 3, xaml.Length - 3));
        Assert.AreEqual("var a = \"Brush_Surface\";\n", Encoding.UTF8.GetString(code));
        CollectionAssert.AreNotEqual(s_bom, code[..3]);

        var second = CodemodRunner.Run(new CodemodOptions(_root, [_root], RewriteOptions.All, true));

        Assert.AreEqual(0, second.Files.Count(static file => file.Changed));
        CollectionAssert.AreEqual(xaml, File.ReadAllBytes(Path.Combine(_root, "TombEditor/A.xaml")));
    }

    [TestMethod]
    public void TheLibraryAndTheTestFolders_AreNeverTouched()
    {
        const string alias = "<Border Background=\"{DynamicResource Brush_Background}\" />";

        WriteHost("DarkUI/DarkUI.WPF/Styles/Own.xaml", false, alias);
        WriteHost("TombEditor/obj/Generated.xaml", false, alias);
        WriteHost("TombEditor/Tests/T.xaml", false, alias);
        WriteHost("TombEditor.Tests/T.xaml", false, alias);
        WriteHost("DarkUI/DarkUI.WPF.Demo/Demo.xaml", false, alias);

        var report = CodemodRunner.Run(new CodemodOptions(_root, [_root], RewriteOptions.All, true));

        CollectionAssert.AreEqual(new[] { "DarkUI/DarkUI.WPF.Demo/Demo.xaml" }, report.Files.Select(static file => file.RelativePath).ToArray());
        StringAssert.Contains(File.ReadAllText(Path.Combine(_root, "DarkUI/DarkUI.WPF/Styles/Own.xaml")), "Brush_Background");

        // A library file named directly is skipped too.
        var direct = CodemodRunner.Run(new CodemodOptions(_root, [Path.Combine(_root, "DarkUI/DarkUI.WPF/Styles/Own.xaml")], RewriteOptions.All, true));

        Assert.AreEqual(0, direct.Files.Count);
    }

    [TestMethod]
    public void AFileOrAFolder_CanBeNamed()
    {
        WriteHost("TombEditor/A.xaml", false, "<A Background=\"{DynamicResource Brush_Background}\" />");
        WriteHost("WadTool/B.xaml", false, "<A Background=\"{DynamicResource Brush_Background}\" />");

        var folder = CodemodRunner.Run(new CodemodOptions(_root, [Path.Combine(_root, "WadTool")], RewriteOptions.All, false));
        var file = CodemodRunner.Run(new CodemodOptions(_root, [Path.Combine(_root, "TombEditor/A.xaml")], RewriteOptions.All, false));

        Assert.AreEqual("WadTool/B.xaml", folder.Files.Single().RelativePath);
        Assert.AreEqual("TombEditor/A.xaml", file.Files.Single().RelativePath);
    }

    [TestMethod]
    public void AFileThatIsNotUtf8_IsReportedAndSkipped()
    {
        File.WriteAllBytes(Path.Combine(_root, "Bad.xaml"), [0x3C, 0xFF, 0xFE, 0x3E]);

        var report = CodemodRunner.Run(new CodemodOptions(_root, [_root], RewriteOptions.All, true));

        Assert.AreEqual(1, report.Problems.Count);
        StringAssert.StartsWith(report.Problems[0], "Bad.xaml");
    }

    private byte[] WriteHost(string relativePath, bool bom, string text)
    {
        string path = Path.Combine(_root, relativePath);
        byte[] body = new UTF8Encoding(false).GetBytes(text);
        byte[] bytes = bom ? [.. s_bom, .. body] : body;

        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? _root);
        File.WriteAllBytes(path, bytes);

        return bytes;
    }

    private void Write(string relativePath, string text)
    {
        string path = Path.Combine(_root, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? _root);
        File.WriteAllText(path, text);
    }
}
