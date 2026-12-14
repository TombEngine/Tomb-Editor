using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Xml;
using System.Xml.Linq;
using TestSupport;

namespace TombEditor.Tests;

/// <summary>
/// The <c>RowDefinitions</c> and <c>ColumnDefinitions</c> attributes of <c>Grid</c> and <c>SpacedGrid</c> in the XAML of Tomb Editor,
/// WadTool and SoundTool.
/// A bad shorthand string fails only when the view loads, so these tests read the source files.
/// </summary>
[TestClass]
public class GridShorthandTests
{
    private const string PresentationNamespace = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private const string SpacedNamespace = "clr-namespace:Nickelony.Toolkit.SpacedPanels.Wpf;assembly=Nickelony.Toolkit.SpacedPanels.Wpf";

    // The dialog that another lane still converts; remove this name when that lane has landed.
    private const string ExemptFile = "OperationDialogWindow.xaml";

    private static readonly Regex s_literalLength = new(@"^(Auto|\*|\d+(\.\d+)?\*?)$", RegexOptions.Compiled);

    private static readonly string s_root = XamlLocalizationKeys.FindRepositoryRoot();

    [TestMethod]
    [DataRow("Grid")]
    [DataRow("spaced:SpacedGrid")]
    public void TheShorthand_ReadsLikeTheElementForm(string owner)
    {
        string[] shorthands = ["Auto,*,2*", "*", "120", "Auto,Auto,0.5*,24"];

        StaUiThread.Run(() =>
        {
            foreach (var shorthand in shorthands)
            {
                var parts = shorthand.Split(',');
                var rows = string.Concat(parts.Select(static part => $"<RowDefinition Height=\"{part}\" />"));
                var columns = string.Concat(parts.Select(static part => $"<ColumnDefinition Width=\"{part}\" />"));
                var header = $"<{owner} xmlns=\"{PresentationNamespace}\" xmlns:spaced=\"{SpacedNamespace}\"";

                var attributes = $"RowDefinitions=\"{shorthand}\" ColumnDefinitions=\"{shorthand}\"";
                var elements = $"<Grid.RowDefinitions>{rows}</Grid.RowDefinitions><Grid.ColumnDefinitions>{columns}</Grid.ColumnDefinitions>";

                var attributeForm = (Grid)XamlReader.Parse($"{header} {attributes} />");
                var elementForm = (Grid)XamlReader.Parse($"{header}>{elements}</{owner}>");

                CollectionAssert.AreEqual(
                    elementForm.RowDefinitions.Select(static row => row.Height).ToList(),
                    attributeForm.RowDefinitions.Select(static row => row.Height).ToList(),
                    $"{owner} rows {shorthand}");
                CollectionAssert.AreEqual(
                    elementForm.ColumnDefinitions.Select(static column => column.Width).ToList(),
                    attributeForm.ColumnDefinitions.Select(static column => column.Width).ToList(),
                    $"{owner} columns {shorthand}");
            }
        });
    }

    [TestMethod]
    public void EveryShorthandAttribute_SitsOnAGridAndParses()
    {
        var problems = new List<string>();
        var found = 0;

        foreach (var (path, document) in LoadViews())
        {
            foreach (var element in document.Descendants())
            {
                foreach (var name in new[] { "RowDefinitions", "ColumnDefinitions" })
                {
                    if (element.Attribute(name) is not { } attribute)
                        continue;

                    found++;

                    if (element.Name.LocalName is not ("Grid" or "SpacedGrid"))
                        problems.Add($"{Where(path, attribute)}: {name} on {element.Name.LocalName}, not a Grid or SpacedGrid.");

                    foreach (var part in attribute.Value.Split(','))
                    {
                        if (!IsGridLength(part))
                            problems.Add($"{Where(path, attribute)}: '{part}' in {name} is not a grid length.");
                    }
                }
            }
        }

        Assert.IsTrue(found > 0, "No shorthand attribute was found; the scan reads the wrong folders.");
        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void NoLongFormBlock_ThatQualifiesForTheShorthand_Remains()
    {
        var problems = new List<string>();

        foreach (var (path, document) in LoadViews().Where(static view => Path.GetFileName(view.File) != ExemptFile))
        {
            var blocks = document.Descendants()
                .Where(static element => element.Name.LocalName is "Grid.RowDefinitions" or "Grid.ColumnDefinitions");

            foreach (var block in blocks)
            {
                var kind = block.Name.LocalName.StartsWith("Grid.Row", StringComparison.Ordinal) ? "Row" : "Column";

                if (block.Parent?.Attribute(kind + "Definitions") is null && Qualifies(block, kind))
                    problems.Add($"{Where(path, block)}: the {kind} definitions qualify for the {kind}Definitions attribute.");
            }
        }

        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    // The rules of the pass: only a literal size or none, no comment, no other attribute.
    private static bool Qualifies(XElement block, string kind)
    {
        var size = kind is "Row" ? "Height" : "Width";

        return block.Elements().Any()
            && !block.Nodes().OfType<XComment>().Any()
            && block.Elements().All(definition => definition.Name.LocalName == kind + "Definition"
                && definition.Attributes().All(attribute => attribute.Name.LocalName == size && s_literalLength.IsMatch(attribute.Value)));
    }

    private static bool IsGridLength(string text)
    {
        try
        {
            return new GridLengthConverter().ConvertFromInvariantString(text.Trim()) is GridLength;
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException)
        {
            return false;
        }
    }

    private static string Where(string path, XObject node)
        => $"{Path.GetRelativePath(s_root, path)}({(node as IXmlLineInfo)?.LineNumber ?? 0})";

    private static IEnumerable<(string File, XDocument Document)> LoadViews()
    {
        var separator = Path.DirectorySeparatorChar;

        return new[] { "TombEditor", "WadTool", "SoundTool" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(s_root, folder), "*.xaml", SearchOption.AllDirectories))
            .Where(file => !file.Contains(separator + "obj" + separator, StringComparison.Ordinal)
                && !file.Contains(separator + "bin" + separator, StringComparison.Ordinal))
            .Select(file => (file, XDocument.Load(file, LoadOptions.SetLineInfo)));
    }
}
