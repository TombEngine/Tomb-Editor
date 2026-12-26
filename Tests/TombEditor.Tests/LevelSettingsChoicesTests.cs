using System.Windows;
using TestSupport;
using TombEditor.Features.DockableViews.ContentBrowser;
using TombEditor.Features.DockableViews.PalettePanel;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests;

/// <summary>What the panels store in the level marks it as changed, so closing it asks to save. A value that the level has already marks nothing.</summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelSettingsChoicesTests
{
    [TestMethod]
    public void TheDefaultTexture_MarksTheLevelWhenItChanges()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var texture = new TextureArea { Texture = new LevelTexture(), TexCoord1 = new(64.0f, 0.0f), TexCoord2 = new(64.0f, 64.0f) };

        AssertMarks(editor, false, () => editor.Service<LevelSettingsChoices>().SetDefaultTexture(TextureArea.None));
        AssertMarks(editor, true, () => editor.Service<LevelSettingsChoices>().SetDefaultTexture(texture));
        Assert.AreEqual(texture, editor.Level.Settings.DefaultTexture);
        AssertMarks(editor, false, () => editor.Service<LevelSettingsChoices>().SetDefaultTexture(texture));
        AssertMarks(editor, true, () => editor.Service<LevelSettingsChoices>().SetDefaultTexture(TextureArea.None));
    }

    [TestMethod]
    public void ThePalette_MarksTheLevelWhenItsColorsChange()
    {
        using var editor = UndoTestSupport.CreateEditor();
        List<ColorC> colors = [.. editor.Level.Settings.Palette];

        AssertMarks(editor, false, () => editor.Service<LevelSettingsChoices>().SetPalette([.. colors]));

        colors[0] = new ColorC(1, 2, 3);

        AssertMarks(editor, true, () => editor.Service<LevelSettingsChoices>().SetPalette(colors));
        Assert.AreEqual(new ColorC(1, 2, 3), editor.Level.Settings.Palette[0]);
    }

    [TestMethod]
    public void TheDefaultTextureAndThePalette_AreUndoSteps()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var texture = new TextureArea { Texture = new LevelTexture(), TexCoord1 = new(64.0f, 0.0f), TexCoord2 = new(64.0f, 64.0f) };
        ColorC[] before = [.. editor.Level.Settings.Palette];
        ColorC[] after = [new ColorC(1, 2, 3), .. before.Skip(1)];

        editor.Level.Settings.Textures.Add((LevelTexture)texture.Texture);
        editor.Service<LevelSettingsChoices>().SetDefaultTexture(texture);
        editor.Service<LevelSettingsChoices>().SetPalette([.. after]);

        AssertMarks(editor, true, editor.UndoManager.Undo);
        CollectionAssert.AreEqual(before, editor.Level.Settings.Palette);
        Assert.AreEqual(texture, editor.Level.Settings.DefaultTexture);

        AssertMarks(editor, true, editor.UndoManager.Undo);
        Assert.AreEqual(TextureArea.None, editor.Level.Settings.DefaultTexture);
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        editor.UndoManager.Redo();
        editor.UndoManager.Redo();

        Assert.AreEqual(texture, editor.Level.Settings.DefaultTexture);
        CollectionAssert.AreEqual(after, editor.Level.Settings.Palette);

        // The values are there already, so there is no step to undo but the two.
        editor.Service<LevelSettingsChoices>().SetDefaultTexture(texture);
        editor.Service<LevelSettingsChoices>().SetPalette([.. after]);
        editor.UndoManager.Undo();
        editor.UndoManager.Undo();

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void ThePalettePanel_ShowsTheColorsOfAnUndo() => StaUiThread.Run(() =>
    {
        DarkUiTestApplication.Install(Application.Current);
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var view = new PaletteView();
        TestPanels.Of(editor).Attach(view);

        try
        {
            ColorC[] before = [.. editor.Level.Settings.Palette];

            view.PaletteGridControl.LoadPalette([new ColorC(1, 2, 3), .. before.Skip(1)]);
            editor.Service<LevelSettingsChoices>().SetPalette(view.PaletteGridControl.Palette);
            editor.UndoManager.Undo();

            CollectionAssert.AreEqual(before, view.PaletteGridControl.Palette.ToArray());
        }
        finally
        {
            view.Cleanup();
        }
    });

    [TestMethod]
    public void ThePalettePanel_MarksTheLevelOnlyWhenAResetChangesTheColors() => StaUiThread.Run(() =>
    {
        DarkUiTestApplication.Install(Application.Current);
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var view = new PaletteView();
        TestPanels.Of(editor).Attach(view);

        try
        {
            AssertMarks(editor, false, view.ResetPalette);

            var other = Level.CreateSimpleLevel();
            other.Settings.Palette = [new ColorC(1, 2, 3), .. other.Settings.Palette];

            AssertMarks(editor, false, () => editor.Level = other);
            AssertMarks(editor, true, view.ResetPalette);
            CollectionAssert.AreEqual(LevelSettings.LoadPalette(), other.Settings.Palette);
        }
        finally
        {
            view.Cleanup();
        }
    });

    [TestMethod]
    public void AFavoriteOfTheContentBrowser_MarksTheLevel() => StaUiThread.Run(() =>
    {
        DarkUiTestApplication.Install(Application.Current);
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var view = new ContentBrowserView();

        TestPanels.Of(editor).Attach(view, static _ => { });

        try
        {
            var model = (ContentBrowserViewModel)view.DataContext;
            var wad = new Wad2 { GameVersion = editor.Level.Settings.GameVersion };
            var id = new WadStaticId(1);

            wad.Statics.Add(id, new WadStatic(id));
            editor.Level.Settings.Wads.Add(InMemoryWad.Create(wad));
            editor.LoadedWadsChange(false);

            AssetItemViewModel item = model.AllItems.Single();

            AssertMarks(editor, true, () => model.ToggleFavorite(item));
            Assert.IsTrue(editor.Level.Settings.Favorites.Contains(item.FavoriteKey));
            AssertMarks(editor, true, () => model.ToggleFavorite(item));
            Assert.AreEqual(0, editor.Level.Settings.Favorites.Count);
            AssertMarks(editor, false, () => editor.Service<LevelSettingsChoices>().SetFavorite(item.FavoriteKey, false));
        }
        finally
        {
            view.Cleanup();
        }
    });

    [TestMethod]
    public void ANewLuaName_MarksTheLevelAndIsOneUndoStep()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var moveable = new MoveableInstance();

        _ = editor.SelectedRoom.AddObject(editor.Level, moveable);

        AssertMarks(editor, true, () => LuaNamesUndoInstance.GenerateMissing(editor.UndoManager, moveable));

        string name = moveable.LuaName;

        Assert.IsFalse(string.IsNullOrEmpty(name));
        AssertMarks(editor, false, () => LuaNamesUndoInstance.GenerateMissing(editor.UndoManager, moveable));
        Assert.AreEqual(name, moveable.LuaName);

        editor.UndoManager.Undo();

        Assert.IsTrue(string.IsNullOrEmpty(moveable.LuaName));
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    private static void AssertMarks(Editor editor, bool expected, Action action)
    {
        editor.HasUnsavedChanges = false;
        action();
        Assert.AreEqual(expected, editor.HasUnsavedChanges);
    }
}
