using System.IO;
using System.Text;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The <c>consumers</c> column of <c>darkui-tokens.json</c> lists the files that read each token, and the tables of
/// <c>darkui-token-table.md</c> beside it are written from the file. Both are generated from the sources by <see cref="TokenConsumers"/> and
/// <see cref="TokenTableDocument"/>: set <c>DARKUI_REGENERATE=1</c> and run this class after a file starts or stops reading a token, or after a token
/// changes, then commit the two files.
/// </summary>
[TestClass]
public class TokenConsumersTests
{
    [TestMethod]
    public void TheConsumersColumn_ListsTheFilesThatReadEachToken()
    {
        string path = BuiltInThemeSources.TokensPath;
        string current = File.ReadAllText(path);
        string expected = TokenConsumers.Rewrite(current, TokenConsumers.Scan(BuiltInThemeSources.ReadSourceTable()));

        if (GoldenFiles.Regenerating)
        {
            if (!string.Equals(Normalize(current), Normalize(expected), StringComparison.Ordinal))
                File.WriteAllText(path, expected, new UTF8Encoding(false));

            return;
        }

        Assert.AreEqual(
            Normalize(expected),
            Normalize(current),
            $"The consumers column of {RepoPaths.Relative(path)} differs from the files that read the tokens. Set {GoldenFiles.RegenerateVariable}=1 and run this test class, then commit the file.");
    }

    [TestMethod]
    public void TheTokenTableDocument_HoldsTheTablesOfTheTokenFile()
    {
        string path = Path.Combine(RepoPaths.Root, "DarkUI", "DarkUI.WPF", "Theming", "darkui-token-table.md");
        string current = Normalize(File.ReadAllText(path));
        var blocks = TokenTableDocument.Build(File.ReadAllText(BuiltInThemeSources.TokensPath), TokenConsumers.Scan(BuiltInThemeSources.ReadSourceTable()));
        string expected = TokenTableDocument.Apply(current, blocks);

        if (GoldenFiles.Regenerating)
        {
            if (!string.Equals(current, expected, StringComparison.Ordinal))
                File.WriteAllText(path, expected.ReplaceLineEndings("\r\n"), new UTF8Encoding(false));

            return;
        }

        Assert.AreEqual(
            expected,
            current,
            $"The generated tables of {RepoPaths.Relative(path)} differ from darkui-tokens.json. Set {GoldenFiles.RegenerateVariable}=1 and run this test class, then commit the file.");
    }

    [TestMethod]
    public void TheScan_FindsTheReadersThatItShould()
    {
        var consumers = TokenConsumers.Scan(BuiltInThemeSources.ReadSourceTable());

        CollectionAssert.Contains(consumers["Color_Button_Background"], "DarkUI/DarkUI.WPF/Styles/Button.xaml", "a token read by its brush key");
        CollectionAssert.Contains(consumers["Color_Surface"], "DarkUI/DarkUI.WPF/Styles/Window.xaml", "a token read by its own name");
        Assert.IsTrue(consumers["Color_Surface"].Any(static file => !file.StartsWith("DarkUI/", StringComparison.Ordinal)), "a token read by a host");
        Assert.IsFalse(consumers.Values.SelectMany(static files => files).Any(static file => file.StartsWith("DarkUI/DarkUI.WPF/Theming/", StringComparison.Ordinal)), "the theming code only names the keys");
        Assert.IsTrue(consumers["Color_Surface"].SequenceEqual(consumers["Color_Surface"].Order(StringComparer.Ordinal)), "sorted");
    }

    private static string Normalize(string text)
        => text.ReplaceLineEndings("\n");
}
