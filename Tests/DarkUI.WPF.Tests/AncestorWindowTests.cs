using System.Text.RegularExpressions;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// A binding that looks for the window around it finds one, without an error, whose data context is not the one it means: the window of a dialog or of an undocked panel belongs to the
/// service that shows the view. So only a file whose root is a window asks for a window; a view asks for its own type or for its dialog view.
/// </summary>
[TestClass]
public class AncestorWindowTests
{
    private static readonly Regex s_reference = new(@"\bAncestorType\s*=\s*""?(?:\{x:Type\s+)?Window\b", RegexOptions.Compiled);
    private static readonly Regex s_root = new(@"<(?:\w+:)?(?<name>\w+)", RegexOptions.Compiled);

    [TestMethod]
    public void OnlyAWindow_LooksForTheWindowAroundItsBindings()
    {
        int references = 0;
        List<string> wrong = [];

        foreach (SourceFile file in SourceScanner.Files.Where(static file => file.IsXaml))
        {
            bool isWindow = s_root.Match(file.Code).Groups["name"].Value.EndsWith("Window", StringComparison.Ordinal);

            foreach (Match reference in s_reference.Matches(file.Code))
            {
                references++;

                if (!isWindow)
                    wrong.Add($"{file.RelativePath}:{file.LineOf(reference.Index)}");
            }
        }

        Assert.IsTrue(references > 0, "The scan finds the bindings.");
        Assert.AreEqual(0, wrong.Count, string.Join(Environment.NewLine, wrong));
    }
}
