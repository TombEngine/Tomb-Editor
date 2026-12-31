using System.Windows;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Features.DockableViews.ContentBrowser;
using TombEditor.Features.DockableViews.PalettePanel;
using TombEditor.LevelProblems;
using TombEditor.Tests.Infrastructure;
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
        using var workspace = Workspace.Create();
        var texture = new TextureArea { Texture = new LevelTexture(), TexCoord1 = new(64.0f, 0.0f), TexCoord2 = new(64.0f, 64.0f) };

        AssertMarks(workspace, false, () => workspace.Get<LevelSettingsChoices>().SetDefaultTexture(TextureArea.None));
        AssertMarks(workspace, true, () => workspace.Get<LevelSettingsChoices>().SetDefaultTexture(texture));
        Assert.AreEqual(texture, workspace.Level.Settings.DefaultTexture);
        AssertMarks(workspace, false, () => workspace.Get<LevelSettingsChoices>().SetDefaultTexture(texture));
        AssertMarks(workspace, true, () => workspace.Get<LevelSettingsChoices>().SetDefaultTexture(TextureArea.None));
    }

    [TestMethod]
    public void ThePalette_MarksTheLevelWhenItsColorsChange()
    {
        using var workspace = Workspace.Create();
        List<ColorC> colors = [.. workspace.Level.Settings.Palette];

        AssertMarks(workspace, false, () => workspace.Get<LevelSettingsChoices>().SetPalette([.. colors]));

        colors[0] = new ColorC(1, 2, 3);

        AssertMarks(workspace, true, () => workspace.Get<LevelSettingsChoices>().SetPalette(colors));
        Assert.AreEqual(new ColorC(1, 2, 3), workspace.Level.Settings.Palette[0]);
    }

    [TestMethod]
    public void ThePaletteAndTheFavorites_LeaveWhatTheChecksFoundAsItIs()
    {
        using var workspace = Workspace.Create();
        var problems = workspace.Get<ILevelProblemList>();
        ColorC[] colors = [new ColorC(1, 2, 3), .. workspace.Level.Settings.Palette.Skip(1)];

        workspace.CheckLevel();
        AssertMarks(workspace, true, () => workspace.Get<LevelSettingsChoices>().SetFavorite("item", true));
        AssertMarks(workspace, true, () => workspace.Get<LevelSettingsChoices>().SetPalette([.. colors]));
        AssertMarks(workspace, true, workspace.Undo.Undo);
        Assert.IsFalse(problems.IsOutdated);

        workspace.Get<LevelSettingsChoices>().SetDefaultTexture(new TextureArea { Texture = new LevelTexture() });
        Assert.IsTrue(problems.IsOutdated);
    }

    [TestMethod]
    public void TheDefaultTextureAndThePalette_AreUndoSteps()
    {
        using var workspace = Workspace.Create();
        var texture = new TextureArea { Texture = new LevelTexture(), TexCoord1 = new(64.0f, 0.0f), TexCoord2 = new(64.0f, 64.0f) };
        ColorC[] before = [.. workspace.Level.Settings.Palette];
        ColorC[] after = [new ColorC(1, 2, 3), .. before.Skip(1)];

        workspace.Level.Settings.Textures.Add((LevelTexture)texture.Texture);
        workspace.Get<LevelSettingsChoices>().SetDefaultTexture(texture);
        workspace.Get<LevelSettingsChoices>().SetPalette([.. after]);

        AssertMarks(workspace, true, workspace.Undo.Undo);
        CollectionAssert.AreEqual(before, workspace.Level.Settings.Palette);
        Assert.AreEqual(texture, workspace.Level.Settings.DefaultTexture);

        AssertMarks(workspace, true, workspace.Undo.Undo);
        Assert.AreEqual(TextureArea.None, workspace.Level.Settings.DefaultTexture);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();
        workspace.Undo.Redo();

        Assert.AreEqual(texture, workspace.Level.Settings.DefaultTexture);
        CollectionAssert.AreEqual(after, workspace.Level.Settings.Palette);

        // The values are there already, so there is no step to undo but the two.
        workspace.Get<LevelSettingsChoices>().SetDefaultTexture(texture);
        workspace.Get<LevelSettingsChoices>().SetPalette([.. after]);
        workspace.Undo.Undo();
        workspace.Undo.Undo();

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void ThePalettePanel_ShowsTheColorsOfAnUndo() => StaUiThread.Run(() =>
    {
        DarkUiTestApplication.Install(Application.Current);
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var view = new PaletteView();
        TestPanels.Of(workspace).Attach(view);

        try
        {
            ColorC[] before = [.. workspace.Level.Settings.Palette];

            view.PaletteGridControl.LoadPalette([new ColorC(1, 2, 3), .. before.Skip(1)]);
            workspace.Get<LevelSettingsChoices>().SetPalette(view.PaletteGridControl.Palette);
            workspace.Undo.Undo();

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
        using var workspace = Workspace.Create();
        var view = new PaletteView();
        TestPanels.Of(workspace).Attach(view);

        try
        {
            AssertMarks(workspace, false, view.ResetPalette);

            var other = Level.CreateSimpleLevel();
            other.Settings.Palette = [new ColorC(1, 2, 3), .. other.Settings.Palette];

            AssertMarks(workspace, false, () => workspace.Open(other));
            AssertMarks(workspace, true, view.ResetPalette);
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
        using var workspace = Workspace.Create();
        var view = new ContentBrowserView();

        TestPanels.Of(workspace).Attach(view, static _ => { });

        try
        {
            var model = (ContentBrowserViewModel)view.DataContext;
            var wad = new Wad2 { GameVersion = workspace.Level.Settings.GameVersion };
            var id = new WadStaticId(1);

            wad.Statics.Add(id, new WadStatic(id));
            workspace.Level.Settings.Wads.Add(InMemoryWad.Create(wad));
            workspace.Document.AnnounceLoadedWadsChange(false);

            AssetItemViewModel item = model.AllItems.Single();

            AssertMarks(workspace, true, () => model.ToggleFavorite(item));
            Assert.IsTrue(workspace.Level.Settings.Favorites.Contains(item.FavoriteKey));
            AssertMarks(workspace, true, () => model.ToggleFavorite(item));
            Assert.AreEqual(0, workspace.Level.Settings.Favorites.Count);
            AssertMarks(workspace, false, () => workspace.Get<LevelSettingsChoices>().SetFavorite(item.FavoriteKey, false));
        }
        finally
        {
            view.Cleanup();
        }
    });

    [TestMethod]
    public void ANewLuaName_MarksTheLevelAndIsOneUndoStep()
    {
        using var workspace = Workspace.Create();
        var moveable = new MoveableInstance();

        _ = workspace.Room.AddObject(workspace.Level, moveable);

        AssertMarks(workspace, true, () => LuaNamesUndoInstance.GenerateMissing(workspace.Undo, moveable));

        string name = moveable.LuaName;

        Assert.IsFalse(string.IsNullOrEmpty(name));
        AssertMarks(workspace, false, () => LuaNamesUndoInstance.GenerateMissing(workspace.Undo, moveable));
        Assert.AreEqual(name, moveable.LuaName);

        workspace.Undo.Undo();

        Assert.IsTrue(string.IsNullOrEmpty(moveable.LuaName));
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    private static void AssertMarks(Workspace workspace, bool expected, Action action)
    {
        workspace.Document.MarkSaved();
        action();
        Assert.AreEqual(expected, workspace.Document.HasUnsavedChanges);
    }
}
