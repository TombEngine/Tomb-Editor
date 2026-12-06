using R8Codemod;
using static DarkUI.WPF.Tests.Codemod.CodemodFixtures;

namespace DarkUI.WPF.Tests.Codemod;

/// <summary>The codemod on C#: the string forms of the old keys that the alias guard counts, and the reads of <c>Defaults</c> that stay by hand.</summary>
[TestClass]
public class CSharpRewriteTests
{
    [TestMethod]
    public void TheStringForms_OfAnOldKey_AreRenamed()
    {
        const string text = """
            border.SetResourceReference(Border.BackgroundProperty, "Brush_Background");
            var colour = TryFindResource("Color_Background") is Color found ? found : fallback;
            var brush = (Brush)FindResource("Brush_Background_Low");
            Color background = GetColor("Color_Background", Color.FromRgb(0x3C, 0x3F, 0x41));
            """;
        var result = Rewrite("A.cs", text);

        Assert.AreEqual(
            text.Replace("\"Brush_Background\"", "\"Brush_Surface\"", StringComparison.Ordinal)
                .Replace("\"Color_Background\"", "\"Color_Surface\"", StringComparison.Ordinal)
                .Replace("\"Brush_Background_Low\"", "\"Brush_Surface_Sunken\"", StringComparison.Ordinal),
            result.Text);
        Assert.AreEqual(4, result.Edits.Count);
    }

    [TestMethod]
    public void AKeyThatIsOnlyTheStartOfAString_IsRefused()
    {
        const string text = "var a = \"Brush_Background and more\"; var b = \"Brush_Background_Other\";";
        var result = Rewrite("A.cs", text);

        // The guard counts the first (the key ends at the space) and not the second (a longer word).
        Assert.AreEqual(text, result.Text);
        Assert.AreEqual(1, result.Refusals.Count);
        StringAssert.Contains(result.Refusals[0].Reason, "start of a longer string");
    }

    [TestMethod]
    public void AStringThatDefinesTheKey_IsRefused()
    {
        const string text = "Resources[\"Brush_Background\"] = brush;\r\nresources.Add(\"Brush_Background_Low\", brush);";
        var result = Rewrite("A.cs", text);

        Assert.AreEqual(text, result.Text);
        Assert.AreEqual(2, result.Refusals.Count);
    }

    [TestMethod]
    public void ALegacyOrNumericKey_InCode_IsRefused()
    {
        var result = Rewrite("A.cs", "var a = \"Brush_HoverHighlight\"; var b = \"Opacity_HoveredHighlight\";");

        Assert.AreEqual(2, result.Refusals.Count);
        Assert.AreEqual(0, result.Edits.Count);
    }

    [TestMethod]
    public void CommentsInCode_AreNotRewritten()
    {
        const string text = "// Reads \"Brush_Background\" here.\r\n/* \"Color_Background\" */\r\nvar x = 1;";
        var result = Rewrite("A.cs", text);

        Assert.AreEqual(text, result.Text);
        Assert.AreEqual(0, result.Edits.Count + result.Refusals.Count);
    }

    [TestMethod]
    public void ADefaultsRead_IsCountedAndLeftForTheHand_OnlyInAFileOfDarkUi()
    {
        const string text = "using DarkUI.WPF;\r\nvar width = Defaults.SmallThicknessWidth + Defaults.CurrentTheme.GetHashCode();";
        var result = Rewrite("A.cs", text);

        Assert.AreEqual(text, result.Text);
        Assert.AreEqual(1, result.Refusals.Count);
        Assert.AreEqual(UseKind.Defaults, result.Refusals[0].Kind);
        Assert.AreEqual(0, Rewrite("B.cs", "var width = Defaults.SmallThicknessWidth;").Refusals.Count);
    }

    [TestMethod]
    public void TheRewriteOfCode_IsIdempotent()
    {
        var first = Rewrite("A.cs", "var a = \"Brush_Background\";");
        var second = Rewrite("A.cs", first.Text);

        Assert.AreEqual("var a = \"Brush_Surface\";", first.Text);
        Assert.AreEqual(first.Text, second.Text);
        Assert.AreEqual(0, second.Edits.Count);
    }

    [TestMethod]
    public void AnOverlayPairKey_InCode_IsRefusedAsAnOverlayPair()
    {
        var result = Rewrite("A.cs", "var a = \"Brush_CheckedHighlight\";");

        Assert.AreEqual(0, result.Edits.Count);
        StringAssert.Contains(result.Refusals.Single().Reason, "overlay pair: migrate by hand (I2/I7)");
    }
}
