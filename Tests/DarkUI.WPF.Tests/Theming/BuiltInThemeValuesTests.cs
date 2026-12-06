using System.IO;
using System.Text;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The Light and Black values of <c>darkui-tokens.json</c> are the resolved colours of the theme files in <c>Themes</c> (rework step R7). Set
/// <c>DARKUI_REGENERATE=1</c> and run this class to rewrite those values after a theme file changed, then commit the token table. Dark and
/// Classic are not touched: their values are edited in the token table itself.
/// </summary>
[TestClass]
public class BuiltInThemeValuesTests
{
    [TestMethod]
    public void TheLightAndBlackValues_AreTheResolvedColoursOfTheThemeFiles()
    {
        string path = BuiltInThemeSources.TokensPath;
        string current = File.ReadAllText(path);
        string expected = BuiltInThemeSources.Rewrite(current, BuiltInThemeSources.ResolveAll());

        if (GoldenFiles.Regenerating)
        {
            File.WriteAllText(path, expected, new UTF8Encoding(false));

            return;
        }

        Assert.AreEqual(
            expected,
            current,
            $"The Light or Black values of {RepoPaths.Relative(path)} differ from the resolved theme files. If a theme file changed, set "
            + $"{GoldenFiles.RegenerateVariable}=1 and run this test class, then commit the token table.");
    }

    [TestMethod]
    public void TheLightAndBlackValues_LeaveTheDarkAndClassicValuesAlone()
    {
        string current = File.ReadAllText(BuiltInThemeSources.TokensPath);
        string rewritten = BuiltInThemeSources.Rewrite(current, BuiltInThemeSources.ResolveAll());

        string[] changed = [.. current.Split('\n').Zip(rewritten.Split('\n'), static (before, after) => (before, after)).Where(static pair => pair.before != pair.after).Select(static pair => pair.before)];

        Assert.IsTrue(changed.All(static line => line.Contains("\"Light\"", StringComparison.Ordinal) || line.Contains("\"Black\"", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void TheSurfaceValues_OfLightAndBlack_AreOpaque()
    {
        foreach (var (theme, definition) in BuiltInThemeSources.ResolveAll())
        {
            foreach (var token in BuiltInThemeSources.ReadSourceTable().Tokens.Where(static token => token.Kind == TokenKind.Surface))
                Assert.AreEqual(255, definition.Colors[token.Name].A, $"{theme}: {token.Name}");
        }
    }
}
