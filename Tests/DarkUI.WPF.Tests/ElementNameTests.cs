using System.Text.RegularExpressions;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// A binding to the name of an element finds nothing, without an error, when no element of the file has that name: the first focus of a window goes nowhere, or a label opens nothing.
/// </summary>
[TestClass]
public class ElementNameTests
{
    private static readonly Regex s_name = new(@"\b(?:x:)?Name\s*=\s*""(?<name>\w+)""", RegexOptions.Compiled);
    private static readonly Regex s_reference = new(@"\bElementName\s*=\s*""?(?<name>\w+)", RegexOptions.Compiled);

    [TestMethod]
    public void EveryElementThatABindingNames_IsInItsFile()
    {
        int references = 0;
        List<string> missing = [];

        foreach (SourceFile file in SourceScanner.Files.Where(static file => file.IsXaml))
        {
            HashSet<string> names = [.. s_name.Matches(file.Code).Select(static match => match.Groups["name"].Value)];

            foreach (Match reference in s_reference.Matches(file.Code))
            {
                references++;

                if (!names.Contains(reference.Groups["name"].Value))
                    missing.Add($"{file.RelativePath}:{file.LineOf(reference.Index)} {reference.Groups["name"].Value}");
            }
        }

        Assert.IsTrue(references > 50, "The scan finds the bindings.");
        Assert.AreEqual(0, missing.Count, string.Join(Environment.NewLine, missing));
    }
}
