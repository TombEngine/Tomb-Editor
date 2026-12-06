using System.IO;
using System.Text;
using System.Windows;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The committed <c>Dictionaries/DesignTime.xaml</c> (rework step R4) is the Dark palette as the XAML designer needs it, written by the same code
/// that builds the run-time dictionary. Set <c>DARKUI_REGENERATE=1</c> and run this class to rewrite the file after the token table changed, then
/// commit it. The file is a design-time resource only: no run-time dictionary merges it.
/// </summary>
[TestClass]
public class DesignTimeDictionaryTests
{
    private const string FileName = "DesignTime.xaml";

    private static string FilePath
        => Path.Combine(RepoPaths.Root, "DarkUI", "DarkUI.WPF", "Dictionaries", FileName);

    [TestMethod]
    public void TheCommittedFile_IsWhatTheGeneratorWritesForDark()
    {
        string expected = DesignTimeDictionaryWriter.Write(Theme.Dark);

        if (GoldenFiles.Regenerating)
        {
            File.WriteAllText(FilePath, expected, new UTF8Encoding(false));

            return;
        }

        Assert.AreEqual(
            expected.ReplaceLineEndings("\n"),
            File.ReadAllText(FilePath).ReplaceLineEndings("\n"),
            $"{RepoPaths.Relative(FilePath)} differs from the generated Dark palette. Set {GoldenFiles.RegenerateVariable}=1 and run this test class, then commit the file.");
    }

    [TestMethod]
    public void TheFile_LoadsWithEveryKeyAndValueOfTheBuiltDarkDictionary()
    {
        DarkUiTestHost.Run(() =>
        {
            var loaded = new ResourceDictionary { Source = new Uri("pack://application:,,,/DarkUI.WPF;component/Dictionaries/DesignTime.xaml", UriKind.Absolute) };

            var expected = ReferencePalette.Describe(ThemeDictionaryBuilder.Build(Theme.Dark, TokenTable.Instance, false));
            var actual = ReferencePalette.Describe(loaded);

            Assert.IsTrue(expected.Count > 300, $"Only {expected.Count} keys were built.");
            Assert.AreEqual(0, loaded.MergedDictionaries.Count);

            string[] differences =
            [
                .. expected.Where(pair => !actual.TryGetValue(pair.Key, out string? value) || value != pair.Value).Select(static pair => pair.Key),
                .. actual.Keys.Where(key => !expected.ContainsKey(key))
            ];

            Assert.AreEqual(0, differences.Length, "Keys that differ: " + string.Join(", ", differences.Take(20)));
        });
    }

    [TestMethod]
    public void TheFile_HoldsEveryColourBrushAndAliasKey()
    {
        string text = File.ReadAllText(FilePath);
        var table = TokenTable.Instance;

        foreach (var token in table.Tokens)
        {
            Assert.IsTrue(text.Contains($"x:Key=\"{token.Name}\"", StringComparison.Ordinal), token.Name);
            Assert.IsTrue(text.Contains($"x:Key=\"{ThemeDictionaryBuilder.BrushKey(token.Name)}\"", StringComparison.Ordinal), ThemeDictionaryBuilder.BrushKey(token.Name));
        }

        foreach (var alias in table.Aliases.Where(static alias => !alias.Key.StartsWith('[')))
            Assert.IsTrue(text.Contains($"x:Key=\"{alias.Key}\"", StringComparison.Ordinal), alias.Key);
    }

    [TestMethod]
    public void NoRunTimeDictionary_MergesTheFile()
    {
        string root = Path.Combine(RepoPaths.Root, "DarkUI", "DarkUI.WPF");
        string[] sources = [.. new[] { "*.xaml", "*.cs" }.SelectMany(pattern => Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories))];

        foreach (string path in sources.Where(static path => !IsGeneratedOrDesignTime(path)))
            Assert.IsFalse(File.ReadAllText(path).Contains(FileName, StringComparison.Ordinal), $"{RepoPaths.Relative(path)} refers to {FileName}.");
    }

    private static bool IsGeneratedOrDesignTime(string path)
        => path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            || path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            || path.EndsWith(FileName, StringComparison.Ordinal)
            || path.EndsWith("DesignTimeDictionaryWriter.cs", StringComparison.Ordinal);
}
