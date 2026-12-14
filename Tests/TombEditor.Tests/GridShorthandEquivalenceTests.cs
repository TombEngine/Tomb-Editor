using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Xml;
using System.Xml.Linq;
using TestSupport;

namespace TombEditor.Tests;

/// <summary>
/// The Grid shorthand pass turned <c>Grid.RowDefinitions</c> and <c>Grid.ColumnDefinitions</c> blocks of the XAML of Tomb Editor, WadTool and SoundTool
/// into the <c>RowDefinitions</c> and <c>ColumnDefinitions</c> attributes. These tests compare, for every Grid of every converted file, the file before
/// and after: the count of rows and columns, and per definition the unit type and the value.
/// </summary>
/// <remarks>
/// The old text is not kept in the repository. The test reads each conversion commit and its parent from git, so it is deterministic and does not
/// follow later edits of the views. When git or the commits are not reachable (a shallow clone, or a history that was squashed), it is inconclusive.
/// </remarks>
[TestClass]
public class GridShorthandEquivalenceTests
{
    private const string PresentationNamespace = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    // One commit per tool, each with the commit before it as the baseline.
    private static readonly string[] s_conversionCommits =
    [
        "4d4dcf5701136914f367e3c9474cac7b9c86de2b",
        "7d64a309f62778b974036df42ea6ede3c8da59b0",
        "1507392fa43fe2fe26d6d9707e39e1d11052a144"
    ];

    private readonly record struct Length(GridUnitType Type, double Value)
    {
        public override string ToString()
            => Type is GridUnitType.Auto ? "Auto" : Value.ToString(CultureInfo.InvariantCulture) + (Type is GridUnitType.Star ? "*" : string.Empty);
    }

    private sealed record GridShape(string Description, IReadOnlyList<Length> Rows, IReadOnlyList<Length> Columns, int LongBlocks, int Attributes);

    [TestMethod]
    public void EveryConvertedGrid_KeepsItsRowsAndColumns()
    {
        var root = XamlLocalizationKeys.FindRepositoryRoot();
        var gridsCompared = 0;
        var blocksConverted = 0;
        var filesCompared = 0;

        foreach (var commit in s_conversionCommits)
        {
            if (!TryGit(root, ["cat-file", "-e", commit + "^{commit}"], out _) || !TryGit(root, ["cat-file", "-e", commit + "^^{commit}"], out _))
                Assert.Inconclusive("The conversion commit " + commit + " and its parent are not in this clone.");

            foreach (var file in ChangedXamlFiles(root, commit))
            {
                var before = Parse(file, ReadFromGit(root, commit + "^", file));
                var after = Parse(file, ReadFromGit(root, commit, file));

                Assert.AreEqual(before.Count, after.Count, file + ": the count of grids changed.");

                for (var i = 0; i < before.Count; i++)
                {
                    AssertSameDefinitions(file, before[i], after[i], "rows", before[i].Rows, after[i].Rows);
                    AssertSameDefinitions(file, before[i], after[i], "columns", before[i].Columns, after[i].Columns);
                    gridsCompared++;
                }

                // Each removed block became exactly one attribute.
                var removed = before.Sum(static grid => grid.LongBlocks) - after.Sum(static grid => grid.LongBlocks);
                var added = after.Sum(static grid => grid.Attributes) - before.Sum(static grid => grid.Attributes);

                Assert.IsTrue(removed > 0, file + ": no long-form block was converted.");
                Assert.AreEqual(removed, added, file + ": the removed blocks and the added attributes differ.");

                blocksConverted += removed;
                filesCompared++;
            }
        }

        Assert.IsTrue(filesCompared >= 50, "Too few converted files were compared: " + filesCompared);
        Assert.IsTrue(blocksConverted >= 150, "Too few converted blocks were compared: " + blocksConverted);
        Assert.IsTrue(gridsCompared >= blocksConverted / 2, "Too few grids were compared: " + gridsCompared);
    }

    [TestMethod]
    public void TheFrameworkReadsTheShorthand_AsTheGridLengthConverterReadsIt()
    {
        string[] rows = ["Auto,*,2*", "*", "120", "Auto,Auto,0.5*,24"];

        StaUiThread.Run(() =>
        {
            foreach (var shorthand in rows)
            {
                var grid = (Grid)XamlReader.Parse($"<Grid xmlns=\"{PresentationNamespace}\" RowDefinitions=\"{shorthand}\" ColumnDefinitions=\"{shorthand}\" />");
                var expected = ParseShorthand(shorthand);

                CollectionAssert.AreEqual(expected, grid.RowDefinitions.Select(static row => ToLength(row.Height)).ToList(), shorthand);
                CollectionAssert.AreEqual(expected, grid.ColumnDefinitions.Select(static column => ToLength(column.Width)).ToList(), shorthand);
            }
        });
    }

    [TestMethod]
    public void TheComparison_SeesAChangedDefinition()
    {
        var shape = ParseXaml("<Grid><Grid.RowDefinitions><RowDefinition Height=\"Auto\" /><RowDefinition /></Grid.RowDefinitions></Grid>");
        var same = ParseXaml("<Grid RowDefinitions=\"Auto,*\" />");
        var other = ParseXaml("<Grid RowDefinitions=\"Auto,2*\" />");

        CollectionAssert.AreEqual(shape.Single().Rows.ToList(), same.Single().Rows.ToList());
        CollectionAssert.AreNotEqual(shape.Single().Rows.ToList(), other.Single().Rows.ToList());
        Assert.AreEqual(1, shape.Single().LongBlocks);
        Assert.AreEqual(1, same.Single().Attributes);
    }

    private static void AssertSameDefinitions(string file, GridShape before, GridShape after, string kind, IReadOnlyList<Length> was, IReadOnlyList<Length> now)
    {
        Assert.AreEqual(was.Count, now.Count, $"{file}: {before.Description} vs {after.Description}: the count of {kind} changed.");

        for (var i = 0; i < was.Count; i++)
            Assert.AreEqual(was[i], now[i], $"{file}: {before.Description}: the {kind} definition {i} changed.");
    }

    private static List<GridShape> Parse(string file, string xaml)
    {
        try
        {
            return ParseXaml(xaml);
        }
        catch (Exception exception) when (exception is not AssertFailedException)
        {
            throw new AssertFailedException(file + ": " + exception.Message, exception);
        }
    }

    private static List<GridShape> ParseXaml(string xaml)
    {
        var document = XDocument.Parse(xaml.TrimStart('\uFEFF'), LoadOptions.SetLineInfo);

        return
        [
            .. document.Descendants()
                .Where(static element => element.Name.LocalName is "Grid" or "SpacedGrid")
                .Select(ReadGrid)
        ];
    }

    private static GridShape ReadGrid(XElement grid)
    {
        var info = (IXmlLineInfo)grid;
        var description = $"{grid.Name.LocalName} at line {info.LineNumber}";

        var rows = ReadDefinitions(grid, "Row", out var rowBlocks, out var rowAttributes);
        var columns = ReadDefinitions(grid, "Column", out var columnBlocks, out var columnAttributes);

        return new GridShape(description, rows, columns, rowBlocks + columnBlocks, rowAttributes + columnAttributes);
    }

    private static List<Length> ReadDefinitions(XElement grid, string kind, out int longBlocks, out int attributes)
    {
        var attribute = grid.Attribute(kind + "Definitions");
        var blocks = grid.Elements().Where(element => element.Name.LocalName == "Grid." + kind + "Definitions").ToList();

        Assert.IsFalse(attribute is not null && blocks.Count > 0, "A Grid has the " + kind + " definitions in both forms.");
        Assert.IsTrue(blocks.Count <= 1, "A Grid has two " + kind + " definition blocks.");

        longBlocks = blocks.Count;
        attributes = attribute is null ? 0 : 1;

        if (attribute is not null)
            return ParseShorthand(attribute.Value);

        var sizeName = kind is "Row" ? "Height" : "Width";

        return
        [
            .. blocks.SelectMany(static block => block.Elements())
                .Select(definition => ParseLength(definition.Attribute(sizeName)?.Value ?? "*"))
        ];
    }

    private static List<Length> ParseShorthand(string shorthand)
        => [.. shorthand.Split(',').Select(static part => ParseLength(part.Trim()))];

    private static Length ParseLength(string text)
        => ToLength((GridLength)new GridLengthConverter().ConvertFromInvariantString(text)!);

    private static Length ToLength(GridLength length)
        => new(length.GridUnitType, length.Value);

    private static List<string> ChangedXamlFiles(string root, string commit)
    {
        var output = RunGit(root, ["diff-tree", "--no-commit-id", "--name-only", "-r", "--diff-filter=M", commit]);

        return
        [
            .. output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(static path => path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
        ];
    }

    private static string ReadFromGit(string root, string revision, string file)
        => RunGit(root, ["show", revision + ":" + file]);

    private static string RunGit(string root, string[] arguments)
    {
        if (!TryGit(root, arguments, out var output))
            throw new AssertFailedException("git " + string.Join(' ', arguments) + " failed: " + output);

        return output;
    }

    private static bool TryGit(string root, string[] arguments, out string output)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        try
        {
            using var process = Process.Start(start);

            if (process is null)
            {
                output = "git did not start.";
                return false;
            }

            var errors = process.StandardError.ReadToEndAsync();
            output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();

            if (process.ExitCode is not 0)
            {
                output = errors.GetAwaiter().GetResult();
                return false;
            }

            return true;
        }
        catch (Win32Exception exception)
        {
            output = exception.Message;
            return false;
        }
    }
}
