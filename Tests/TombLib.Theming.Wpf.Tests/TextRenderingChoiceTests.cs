using DarkUI.WPF;
using DarkUI.WPF.Theming;
using System.Windows;
using System.Windows.Media;
using TestSupport;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// The choice "Text rendering" (owner round 6, F82): on a theme that draws aliased text (Classic) the theme service writes the text modes of the window and of the code editor
/// from the choice, in the same swap as the palette; a theme that draws smooth text ignores it. The choice is stored, read at startup, and previewed without a store.
/// </summary>
[TestClass]
public class TextRenderingChoiceTests
{
    private const string Classic = "darkui.classic";

    [TestMethod]
    [DataRow(TextRenderingChoice.Aliased, TextRenderingMode.Aliased, TextFormattingMode.Display, TextRenderingMode.Aliased, TextFormattingMode.Display)]
    [DataRow(TextRenderingChoice.Smooth, TextRenderingMode.Auto, TextFormattingMode.Ideal, TextRenderingMode.Auto, TextFormattingMode.Ideal)]
    [DataRow(TextRenderingChoice.SmoothInScriptEditor, TextRenderingMode.Aliased, TextFormattingMode.Display, TextRenderingMode.Auto, TextFormattingMode.Ideal)]
    public void OnClassic_EachChoiceWritesTheModesOfTheWindowAndOfTheEditor(
        TextRenderingChoice choice,
        TextRenderingMode windowRendering,
        TextFormattingMode windowFormatting,
        TextRenderingMode editorRendering,
        TextFormattingMode editorFormatting)
    {
        using var harness = Harness.WithChoice(Classic, choice);

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();

            AssertModes(windowRendering, windowFormatting, editorRendering, editorFormatting, choice.ToString());
            Assert.IsTrue(harness.Service.IsTextRenderingApplicable);
        });
    }

    [TestMethod]
    public void TheOtherBuiltInThemes_DrawSmoothTextWhateverTheChoice_AndTheChoiceIsNotApplicable()
    {
        foreach (string id in new[] { "darkui.dark", "darkui.light", "darkui.black" })
        {
            foreach (TextRenderingChoice choice in Enum.GetValues<TextRenderingChoice>())
            {
                using var harness = Harness.WithChoice(id, choice);

                StaUiThread.Run(() =>
                {
                    harness.Service.ApplyStored();

                    AssertModes(TextRenderingMode.Auto, TextFormattingMode.Ideal, TextRenderingMode.Auto, TextFormattingMode.Ideal, id + " " + choice);
                    Assert.IsFalse(harness.Service.IsTextRenderingApplicable, id);
                    Assert.IsTrue(harness.Service.HasTextRendering, "The choice is still offered; the page disables it.");
                });
            }
        }
    }

    [TestMethod]
    public void WithoutAStore_ClassicStaysAliased_AndTheChoiceIsNotOffered()
    {
        using var harness = Harness.WithoutStore(Classic);

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();

            Assert.IsFalse(harness.Service.HasTextRendering);
            Assert.IsFalse(harness.Service.IsTextRenderingApplicable);
            Assert.AreEqual(TextRenderingChoice.Aliased, harness.Service.TextRendering);

            AssertModes(TextRenderingMode.Aliased, TextFormattingMode.Display, TextRenderingMode.Aliased, TextFormattingMode.Display, "no store");
        });
    }

    [TestMethod]
    public void AChoiceChangesTheTextAtOnce_WithoutARestart_AndIsKeptAcrossThemeSwitches()
    {
        using var harness = Harness.WithChoice(Classic, TextRenderingChoice.Aliased);

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();

            harness.Service.PreviewTextRendering(TextRenderingChoice.Smooth);
            AssertModes(TextRenderingMode.Auto, TextFormattingMode.Ideal, TextRenderingMode.Auto, TextFormattingMode.Ideal, "smooth");

            harness.Service.PreviewTextRendering(TextRenderingChoice.SmoothInScriptEditor);
            AssertModes(TextRenderingMode.Aliased, TextFormattingMode.Display, TextRenderingMode.Auto, TextFormattingMode.Ideal, "script editor only");

            harness.Service.Preview("darkui.dark");
            AssertModes(TextRenderingMode.Auto, TextFormattingMode.Ideal, TextRenderingMode.Auto, TextFormattingMode.Ideal, "Dark");
            Assert.IsFalse(harness.Service.IsTextRenderingApplicable);

            harness.Service.Preview(Classic);
            AssertModes(TextRenderingMode.Aliased, TextFormattingMode.Display, TextRenderingMode.Auto, TextFormattingMode.Ideal, "Classic again keeps the choice");
            Assert.IsTrue(harness.Service.IsTextRenderingApplicable);
        });
    }

    [TestMethod]
    public void APreview_IsNotStored_AFollowingApplyStoredKeepsIt_AndRevertTakesTheStoredChoiceBack()
    {
        using var harness = Harness.WithChoice(Classic, TextRenderingChoice.Smooth);

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();
            harness.Service.PreviewTextRendering(TextRenderingChoice.SmoothInScriptEditor);

            Assert.AreEqual(TextRenderingChoice.Smooth, harness.Store.Load(), "A preview stores nothing.");
            Assert.AreEqual(TextRenderingChoice.Smooth, harness.Service.StoredTextRendering);

            harness.Service.ApplyStored();

            Assert.AreEqual(TextRenderingChoice.SmoothInScriptEditor, harness.Service.TextRendering, "The way back of a theme preview keeps the pending choice.");

            harness.Service.RevertTextRendering();

            Assert.AreEqual(TextRenderingChoice.Smooth, harness.Service.TextRendering);
            AssertModes(TextRenderingMode.Auto, TextFormattingMode.Ideal, TextRenderingMode.Auto, TextFormattingMode.Ideal, "reverted");
        });
    }

    [TestMethod]
    public void AStoredChoice_IsPersisted_AndAppliedAtTheNextStart()
    {
        using var first = Harness.WithChoice(Classic, TextRenderingChoice.Aliased);

        StaUiThread.Run(() =>
        {
            first.Service.ApplyStored();

            first.Service.StoreTextRenderingAsync(TextRenderingChoice.SmoothInScriptEditor).GetAwaiter().GetResult();

            Assert.AreEqual(TextRenderingChoice.SmoothInScriptEditor, first.Store.Load());
            Assert.AreEqual(TextRenderingChoice.SmoothInScriptEditor, first.Service.StoredTextRendering);
            AssertModes(TextRenderingMode.Aliased, TextFormattingMode.Display, TextRenderingMode.Auto, TextFormattingMode.Ideal, "stored");
        });

        // The next start reads what the store holds, in the first apply of the theme.
        using var next = Harness.WithChoice(Classic, first.Store.Load());

        StaUiThread.Run(() =>
        {
            next.Service.ApplyStored();

            Assert.AreEqual(TextRenderingChoice.SmoothInScriptEditor, next.Service.TextRendering);
            AssertModes(TextRenderingMode.Aliased, TextFormattingMode.Display, TextRenderingMode.Auto, TextFormattingMode.Ideal, "next start");
        });
    }

    [TestMethod]
    [DataRow("Smooth", TextRenderingChoice.Smooth)]
    [DataRow("smoothinscripteditor", TextRenderingChoice.SmoothInScriptEditor)]
    [DataRow("Aliased", TextRenderingChoice.Aliased)]
    [DataRow("", TextRenderingChoice.Aliased)]
    [DataRow(null, TextRenderingChoice.Aliased)]
    [DataRow("Crisp", TextRenderingChoice.Aliased)]
    [DataRow("7", TextRenderingChoice.Aliased)]
    public void ASettingsFileName_ParsesToAChoice_AndAnythingElseIsAliased(string? name, TextRenderingChoice expected)
        => Assert.AreEqual(expected, TextRenderingStore.Parse(name));

    private static void AssertModes(TextRenderingMode windowRendering, TextFormattingMode windowFormatting, TextRenderingMode editorRendering, TextFormattingMode editorFormatting, string state)
    {
        Application application = Application.Current;

        Assert.AreEqual(windowRendering, application.FindResource(ThemeDictionaryBuilder.TextRenderingModeKey), state + ": the window rendering.");
        Assert.AreEqual(windowFormatting, application.FindResource(ThemeDictionaryBuilder.TextFormattingModeKey), state + ": the window formatting.");
        Assert.AreEqual(editorRendering, application.FindResource(TextRenderingKeys.EditorRenderingMode), state + ": the editor rendering.");
        Assert.AreEqual(editorFormatting, application.FindResource(TextRenderingKeys.EditorFormattingMode), state + ": the editor formatting.");
    }

    private sealed class Harness : IDisposable
    {
        private Harness(string storedThemeId, ITextRenderingStore? store)
        {
            Store = store ?? TextRenderingStore.InMemory();
            Folder = new TempFolder();

            AppThemeOptions options = new(ThemeSelectionStore.InMemory(storedThemeId), Folder.Path)
            {
                ExtractionFolder = Folder.ExtractionPath,
                Debounce = TimeSpan.FromMilliseconds(50),
                TextRendering = store
            };

            Service = new AppThemeService(options);
        }

        public static Harness WithChoice(string storedThemeId, TextRenderingChoice choice)
            => new(storedThemeId, TextRenderingStore.InMemory(choice));

        public static Harness WithoutStore(string storedThemeId)
            => new(storedThemeId, store: null);

        public TempFolder Folder { get; }

        public ITextRenderingStore Store { get; }

        public AppThemeService Service { get; }

        public void Dispose()
        {
            StaUiThread.Run(() =>
            {
                Service.Dispose();
                ThemeManager.SetContributor(null);
                ThemeManager.Apply(Theme.Dark);
            });

            Folder.Dispose();
        }
    }
}
