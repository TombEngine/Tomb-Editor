using System.IO;
using System.Numerics;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.LevelFiles;
using TombEditor.Documents;
using TombEditor.LevelResources;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Texturing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Undo;

/// <summary>
/// Undo and redo of the actions that change the wads, textures and imported geometry of a level outside the level settings window.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ResourceUndoTests
{
    // Textures

    [TestMethod]
    public void AddedTexturesAreOneUndoStep()
    {
        using var files = new TempFiles();
        using var workspace = Workspace.Create();
        var existing = AddTexture(workspace);

        var added = workspace.Get<LevelTextureFiles>().Add(UndoTestSupport.Owner, [files.CreateImage("a.png"), files.CreateImage("b.png")]).ToList();

        Assert.AreEqual(2, added.Count);
        AssertSame(workspace.Level.Settings.Textures, existing, added[0], added[1]);

        var events = new MessageLog(workspace);
        workspace.Undo.Undo();

        AssertSame(workspace.Level.Settings.Textures, existing);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsTrue(events.OfType<LoadedTexturesChangedMessage>().Any());

        workspace.Undo.Redo();

        AssertSame(workspace.Level.Settings.Textures, existing, added[0], added[1]);
        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Undo.RedoPossible);

        workspace.Undo.Undo();

        AssertSame(workspace.Level.Settings.Textures, existing);
    }

    [TestMethod]
    public void AddingNoTextureAndAddingAWadlessListPushNothing()
    {
        using var workspace = Workspace.Create();

        workspace.Get<LevelTextureFiles>().Add(UndoTestSupport.Owner, []);
        workspace.Get<LevelWadFiles>().AddLoaded([], []);

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void AConvertedTextureIsFoundFromTheFolderOfTheLevel()
    {
        using var files = new TempFiles();
        using var workspace = Workspace.Create();
        string image = files.CreateImage("a.bmp");

        workspace.Level.Settings.LevelFilePath = Path.Combine(Path.GetDirectoryName(image) ?? string.Empty, "a.prj2");

        var texture = workspace.Get<LevelTextureFiles>().Add(UndoTestSupport.Owner, [image]).Single();

        workspace.Get<LevelTextureFiles>().ConvertAllToPng(UndoTestSupport.Owner);

        Assert.AreEqual(Path.Combine(LevelSettings.VariableCreate(VariableType.LevelDirectory), "a.png"), texture.Path);
        Assert.IsNull(texture.LoadException);
    }

    [TestMethod]
    public void AnUndoAfterSaveAsToAnotherFolderKeepsTheFilesOfTheLevel()
    {
        using var files = new TempFiles();
        using var workspace = Workspace.Create();
        string image = files.CreateImage("a.png");
        string folder = Path.GetDirectoryName(image) ?? string.Empty;
        string other = Path.Combine(folder, "other");

        Directory.CreateDirectory(other);
        workspace.Level.Settings.LevelFilePath = Path.Combine(folder, "a.prj2");

        var texture = workspace.Get<LevelTextureFiles>().Add(UndoTestSupport.Owner, [Path.Combine(LevelSettings.VariableCreate(VariableType.LevelDirectory), "a.png")]).Single();
        var changed = workspace.Level.Settings.Clone();

        changed.Wads.Add(new ReferencedWad());
        workspace.Undo.UpdateLevelSettingsWithUndo(changed);
        workspace.Get<LevelFileServices>().WriteTo(Path.Combine(other, "a.prj2"));
        workspace.Undo.Undo();

        LevelSettings settings = workspace.Level.Settings;

        Assert.AreEqual(0, settings.Wads.Count, "The step was undone.");
        Assert.AreEqual(image, settings.MakeAbsolute(settings.Textures.Single(item => item.UniqueID == texture.UniqueID).Path));
    }

    [TestMethod]
    public void UnloadedTexturesComeBackWithTheirPathAndImage()
    {
        using var files = new TempFiles();
        using var workspace = Workspace.Create();
        var texture = workspace.Get<LevelTextureFiles>().Add(UndoTestSupport.Owner, [files.CreateImage("a.png")]).Single();
        var room = workspace.Room;
        var path = texture.Path;
        var absolutePath = texture.AbsolutePath;
        var image = texture.Image;

        PaintFace(room, 2, 2, SectorFace.Floor, texture);
        workspace.Undo.UndoClear();
        Assert.IsNotNull(absolutePath);

        workspace.Get<LevelTextureFiles>().UnloadAll();

        Assert.IsNull(texture.Path);
        Assert.IsTrue(texture.IsUnavailable);
        Assert.AreSame(texture, room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);

        workspace.Undo.Undo();

        Assert.AreEqual(path, texture.Path);
        Assert.AreEqual(absolutePath, texture.AbsolutePath);
        Assert.AreEqual(image, texture.Image);
        Assert.IsTrue(texture.IsAvailable);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();

        Assert.IsNull(texture.Path);
        Assert.IsTrue(texture.IsUnavailable);

        workspace.Undo.Undo();

        Assert.AreEqual(image, texture.Image);
    }

    [TestMethod]
    public void UnloadingNothingToUnloadPushesNothing()
    {
        using var workspace = Workspace.Create();

        workspace.Get<LevelTextureFiles>().UnloadAll();

        Assert.IsFalse(workspace.Undo.UndoPossible);

        // A placeholder that is unloaded already does not change either.
        AddTexture(workspace);
        workspace.Get<LevelTextureFiles>().UnloadAll();

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void RemovedTexturesComeBackAtTheirIndexWithFacesFramesAndDefault()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        var first = AddTexture(workspace);
        var second = AddTexture(workspace);
        var settings = workspace.Level.Settings;
        var both = CreateAnimatedSet("Both", first, second);
        var onlyFirst = CreateAnimatedSet("OnlyFirst", first);

        settings.AnimatedTextureSets.Add(both);
        settings.AnimatedTextureSets.Add(onlyFirst);
        settings.DefaultTexture = TextureAreaOf(second);
        PaintFace(room, 2, 2, SectorFace.Floor, first);
        PaintFace(room, 3, 2, SectorFace.Ceiling, second);

        workspace.Get<LevelTextureFiles>().RemoveAll();

        Assert.AreEqual(0, workspace.Level.Settings.Textures.Count);
        Assert.AreEqual(0, workspace.Level.Settings.AnimatedTextureSets.Count);
        Assert.IsNull(workspace.Level.Settings.DefaultTexture.Texture);
        Assert.IsNull(room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.IsNull(room.Sectors[3, 2].GetFaceTexture(SectorFace.Ceiling).Texture);
        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Undo.Undo();

        settings = workspace.Level.Settings;
        AssertSame(settings.Textures, first, second);
        AssertSame(settings.AnimatedTextureSets, both, onlyFirst);
        AssertSame(both.Frames.Select(frame => frame.Texture).ToList(), first, second);
        AssertSame(onlyFirst.Frames.Select(frame => frame.Texture).ToList(), first);
        Assert.AreSame(second, settings.DefaultTexture.Texture);
        Assert.AreSame(first, room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.AreSame(second, room.Sectors[3, 2].GetFaceTexture(SectorFace.Ceiling).Texture);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();

        Assert.AreEqual(0, workspace.Level.Settings.Textures.Count);
        Assert.IsNull(room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);

        workspace.Undo.Undo();

        AssertSame(workspace.Level.Settings.Textures, first, second);
        Assert.AreSame(first, room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
    }

    [TestMethod]
    public void OneRemovedTextureComesBackWhereItWasAndOthersStay()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        var before = AddTexture(workspace);
        var removed = AddTexture(workspace);
        var after = AddTexture(workspace);
        var settings = workspace.Level.Settings;
        var mixed = CreateAnimatedSet("Mixed", before, removed, after);
        var onlyRemoved = CreateAnimatedSet("OnlyRemoved", removed);

        settings.AnimatedTextureSets.Add(mixed);
        settings.AnimatedTextureSets.Add(onlyRemoved);
        settings.DefaultTexture = TextureAreaOf(removed);
        PaintFace(room, 2, 2, SectorFace.Floor, removed);
        PaintFace(room, 3, 2, SectorFace.Floor, after);
        workspace.Picks.SelectTexture(TextureAreaOf(removed));

        workspace.Get<LevelTextureFiles>().Remove(removed);

        settings = workspace.Level.Settings;
        AssertSame(settings.Textures, before, after);
        AssertSame(settings.AnimatedTextureSets.ToList(), settings.AnimatedTextureSets[0]);
        Assert.AreEqual(2, settings.AnimatedTextureSets[0].Frames.Count);
        Assert.IsNull(settings.DefaultTexture.Texture);
        Assert.IsNull(room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.AreSame(after, room.Sectors[3, 2].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.IsNull(workspace.Picks.Texture.Texture);

        workspace.Undo.Undo();

        settings = workspace.Level.Settings;
        AssertSame(settings.Textures, before, removed, after);
        AssertSame(settings.AnimatedTextureSets, mixed, onlyRemoved);
        AssertSame(mixed.Frames.Select(frame => frame.Texture).ToList(), before, removed, after);
        AssertSame(onlyRemoved.Frames.Select(frame => frame.Texture).ToList(), removed);
        Assert.AreSame(removed, settings.DefaultTexture.Texture);
        Assert.AreSame(removed, room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.AreSame(after, room.Sectors[3, 2].GetFaceTexture(SectorFace.Floor).Texture);

        workspace.Undo.Redo();

        AssertSame(workspace.Level.Settings.Textures, before, after);
        Assert.IsNull(room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
    }

    [TestMethod]
    public void OlderGeometryEntryStaysValidAfterTexturesComeBack()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        var texture = AddTexture(workspace);
        var messages = new List<string>();

        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);

        PaintFace(room, 2, 2, SectorFace.Floor, texture);
        PaintFace(room, 3, 3, SectorFace.Floor, texture);

        // An older step that holds the textured sectors, and the action it protects.
        workspace.Undo.PushGeometryChanged(room);
        room.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, TextureArea.None);

        workspace.Get<LevelTextureFiles>().RemoveAll();

        workspace.Undo.Undo();
        workspace.Undo.Undo();

        Assert.AreEqual(0, messages.Count);
        Assert.AreSame(texture, room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.AreSame(texture, room.Sectors[3, 3].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void ConvertingTexturesToPngIsOneStepThatPointsBackAtTheOldFiles()
    {
        using var files = new TempFiles();
        using var workspace = Workspace.Create();
        var source = files.CreateImage("source.bmp");
        var texture = workspace.Get<LevelTextureFiles>().Add(UndoTestSupport.Owner, [source]).Single();
        var image = texture.Image;
        var absolutePath = texture.AbsolutePath;

        workspace.Undo.UndoClear();
        Assert.IsTrue(texture.IsAvailable);

        CommandHandler.GetCommand("ConvertTexturesToPNG").Execute(new CommandArgs(null, workspace.Get<LevelSession>()));

        Assert.IsTrue(texture.Path.EndsWith("source.png", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(File.Exists(Path.ChangeExtension(source, ".png")));
        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Undo.Undo();

        Assert.IsTrue(texture.Path.EndsWith("source.bmp", StringComparison.OrdinalIgnoreCase));
        Assert.AreEqual(absolutePath, texture.AbsolutePath);
        Assert.AreEqual(image, texture.Image);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();

        Assert.IsTrue(texture.Path.EndsWith("source.png", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void ReplacingTheFilesOfResourcesInPlaceIsOneStep()
    {
        using var files = new TempFiles();
        using var workspace = Workspace.Create();
        var texture = workspace.Get<LevelTextureFiles>().Add(UndoTestSupport.Owner, [files.CreateImage("old.png")]).Single();
        var wad = new ReferencedWad(workspace.Level.Settings, files.CreateWad("old.wad2", TRVersion.Game.TombEngine));
        var oldImage = texture.Image;
        var oldWad = wad.Wad;
        var oldTexturePath = texture.Path;
        var oldWadPath = wad.Path;

        workspace.Level.Settings.Wads.Add(wad);
        workspace.Undo.UndoClear();

        // What ResourceReplacement does once the user has picked the new files.
        using (workspace.Undo.BeginResourceChange())
        {
            texture.SetPath(workspace.Level.Settings, files.CreateImage("new.png"));
            wad.SetPath(workspace.Level.Settings, files.CreateWad("new.wad2", TRVersion.Game.TombEngine));
        }

        Assert.AreNotEqual(oldImage, texture.Image);
        Assert.AreNotSame(oldWad, wad.Wad);

        workspace.Undo.Undo();

        Assert.AreEqual(oldTexturePath, texture.Path);
        Assert.AreEqual(oldWadPath, wad.Path);
        Assert.AreEqual(oldImage, texture.Image);
        Assert.AreSame(oldWad, wad.Wad);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();

        Assert.AreNotEqual(oldTexturePath, texture.Path);
        Assert.AreNotEqual(oldWadPath, wad.Path);
    }

    [TestMethod]
    public void AScopeWithoutAChangePushesNothing()
    {
        using var files = new TempFiles();
        using var workspace = Workspace.Create();
        var texture = workspace.Get<LevelTextureFiles>().Add(UndoTestSupport.Owner, [files.CreateImage("a.png")]).Single();

        workspace.Undo.UndoClear();

        // The path is set to itself, so the file is read again and the values stay the same.
        using (workspace.Undo.BeginResourceChange())
            texture.SetPath(workspace.Level.Settings, texture.Path);

        Assert.IsNotNull(texture.Path);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void AScopeThatEndsAfterAnotherLevelWasOpenedPushesNothing()
    {
        using var workspace = Workspace.Create();

        AddTexture(workspace);

        var scope = workspace.Undo.BeginResourceChange();

        workspace.Level.Settings.Textures[0].SetPath(workspace.Level.Settings, "other.png");
        workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TombEngine));
        scope.Dispose();
        scope.Dispose();

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void UndoIsBlockedWhileTheFilesOfAResourceAreReplacedInTheBackground()
    {
        using var files = new TempFiles();
        var context = new QueuedSynchronizationContext();
        using var workspace = Workspace.Create(thread: context);
        var texture = workspace.Get<LevelTextureFiles>().Add(UndoTestSupport.Owner, [files.CreateImage("old.png")]).Single();
        var oldPath = texture.Path;
        var changed = workspace.Level.Settings.Clone();

        changed.FastMode = true;
        workspace.Undo.UpdateLevelSettingsWithUndo(changed);

        Assert.IsTrue(workspace.Undo.UndoPossible);

        using var reload = StartPendingReload(workspace, context, texture, files.CreateImage("new.png"));

        // The files are replaced and the step is not pushed yet: undo does nothing, and the older step is untouched.
        Assert.IsFalse(workspace.Undo.UndoPossible);
        workspace.Undo.Undo();
        Assert.IsTrue(workspace.Level.Settings.FastMode);

        reload.Finish(context);

        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.AreNotEqual(oldPath, texture.Path);

        workspace.Undo.Undo();

        Assert.AreEqual(oldPath, texture.Path);
        Assert.IsTrue(workspace.Level.Settings.FastMode);

        workspace.Undo.Undo();

        Assert.IsFalse(workspace.Level.Settings.FastMode);
    }

    [TestMethod]
    public void OtherResourceActionsAreRefusedWhileAReloadIsPending()
    {
        using var files = new TempFiles();
        var context = new QueuedSynchronizationContext();
        using var workspace = Workspace.Create(thread: context);
        var texture = workspace.Get<LevelTextureFiles>().Add(UndoTestSupport.Owner, [files.CreateImage("old.png")]).Single();

        var events = new MessageLog(workspace);

        using var reload = StartPendingReload(workspace, context, texture, files.CreateImage("new.png"));

        workspace.Get<LevelTextureFiles>().RemoveAll();
        workspace.Get<LevelTextureFiles>().Remove(texture);
        workspace.Get<LevelTextureFiles>().UnloadAll();
        workspace.Get<LevelWadFiles>().RemoveAll();
        workspace.Get<LevelWadFiles>().AddLoaded([new ReferencedWad()], []);

        Assert.IsTrue(workspace.Get<LevelTextureFiles>().Add(UndoTestSupport.Owner, [files.CreateImage("other.png")]).Count() == 0);
        Assert.IsFalse(workspace.Get<ResourceReplacement>().Replace(UndoTestSupport.Owner, workspace.Level.Settings, texture, files.CreateImage("again.png")));
        AssertSame(workspace.Level.Settings.Textures, texture);
        Assert.AreEqual(0, workspace.Level.Settings.Wads.Count);
        Assert.IsTrue(events.OfType<NotificationPostedMessage>().Count(message => message.Text.Contains("still being reloaded")) >= 7);

        reload.Finish(context);

        // The pending change is over, so the actions run again, and the steps are in the order of the actions.
        workspace.Get<LevelTextureFiles>().RemoveAll();

        Assert.AreEqual(0, workspace.Level.Settings.Textures.Count);

        workspace.Undo.Undo();

        AssertSame(workspace.Level.Settings.Textures, texture);
        Assert.AreNotEqual("old.png", Path.GetFileName(texture.Path));

        workspace.Undo.Undo();

        Assert.AreEqual("old.png", Path.GetFileName(texture.Path));
    }

    [TestMethod]
    public void AFailedPushIsLoggedAndTheUserIsToldUnlessTheActionFailed()
    {
        using var files = new TempFiles();
        using var workspace = Workspace.Create();
        var texture = workspace.Get<LevelTextureFiles>().Add(UndoTestSupport.Owner, [files.CreateImage("a.png")]).Single();

        var events = new MessageLog(workspace);

        // The listeners of the undo stack run when a step is pushed, so a failing listener makes the push fail.
        workspace.Undo.UndoStackChanged += Fail;

        // A normal end of the scope does not throw, and the user is told that the action is not in the undo history.
        var scope = workspace.Undo.BeginResourceChange();

        texture.SetPath(workspace.Level.Settings, null);
        scope.Dispose();

        var warnings = events.OfType<NotificationPostedMessage>().Where(message => message.Type == PopupType.Warning).ToList();

        Assert.AreEqual(1, warnings.Count);
        Assert.IsTrue(warnings[0].Text.Contains("undo history"));

        // When the action failed, the scope only logs, because the user is told about the failure of the action.
        events.Clear();
        scope = workspace.Undo.BeginResourceChange();
        texture.SetPath(workspace.Level.Settings, "other.png");
        scope.Fail();

        Assert.AreEqual(0, events.OfType<NotificationPostedMessage>().Count(message => message.Type == PopupType.Warning));

        // The history tells its listeners when the level closes, too.
        workspace.Undo.UndoStackChanged -= Fail;

        static void Fail(object? sender, EventArgs e)
            => throw new InvalidOperationException("Listener failed.");
    }

    [TestMethod]
    public void TheUndoBlockOfAScopeIsReleasedAlsoWhenAnExceptionUnwinds()
    {
        using var workspace = Workspace.Create();
        var changed = workspace.Level.Settings.Clone();

        changed.FastMode = true;
        workspace.Undo.UpdateLevelSettingsWithUndo(changed);

        Assert.ThrowsException<InvalidOperationException>(() =>
        {
            using var scope = workspace.Undo.BeginResourceChange(null, "blocked");

            Assert.IsFalse(workspace.Undo.UndoPossible);
            throw new InvalidOperationException();
        });

        Assert.IsTrue(workspace.Undo.UndoPossible);
    }

    // Tools that keep the lists of the settings

    [TestMethod]
    public void TheChangesOfTheAnimatedTexturesWindow_AreOneStepUnderItsName()
    {
        using var workspace = Workspace.Create();
        List<AnimatedTextureSet> sets = workspace.Level.Settings.AnimatedTextureSets;

        sets.Add(new AnimatedTextureSet { Name = "Water" });

        using var context = workspace.MakeTool<TombEditorAnimatedTexturesContext>("Animated textures");

        context.RecordChanges();

        Assert.IsFalse(workspace.Undo.UndoPossible);

        // The window writes into the sets.
        context.AnimatedTextureSets[0].Name = "Lava";
        context.AnimatedTextureSets.Add(new AnimatedTextureSet { Name = "New" });
        context.RecordChanges();

        Assert.AreEqual("Animated textures", workspace.Undo.Bridge.NextUndoDescription);

        // What it writes later belongs to the next step.
        context.AnimatedTextureSets[0].Name = "Acid";
        context.RecordChanges();
        context.RecordChanges();

        AssertNames("Acid, New");
        workspace.Undo.Undo();
        AssertNames("Lava, New");
        workspace.Undo.Undo();
        AssertNames("Water");
        Assert.IsFalse(workspace.Undo.UndoPossible);
        workspace.Undo.Redo();
        AssertNames("Lava, New");
        workspace.Undo.Redo();
        AssertNames("Acid, New");

        void AssertNames(string expected)
            => Assert.AreEqual(expected, string.Join(", ", workspace.Level.Settings.AnimatedTextureSets.Select(static set => set.Name)));
    }

    [TestMethod]
    public void TheAnimatedTexturesContextClosesWhenTheSettingsAreReplaced()
    {
        using var workspace = Workspace.Create();
        var context = workspace.MakeTool<TombEditorAnimatedTexturesContext>();
        var closed = 0;
        var replaced = new List<LevelSettingsReplacedMessage>();

        context.OnContextInvalidated = () => closed++;
        workspace.Hear(eventObject =>
        {
            if (eventObject is LevelSettingsReplacedMessage replacedEvent)
                replaced.Add(replacedEvent);
        });

        var listBefore = context.AnimatedTextureSets;

        workspace.Level.Settings.Wads.Add(new ReferencedWad());

        // A removal replaces the settings, so the list that the window keeps is not the list of the level any more.
        workspace.Get<LevelWadFiles>().RemoveAll();

        Assert.AreEqual(1, closed);
        Assert.AreEqual(1, replaced.Count);
        Assert.AreSame(workspace.Level.Settings, replaced[0].Current);
        Assert.AreNotSame(listBefore, workspace.Level.Settings.AnimatedTextureSets);

        // A new window binds to the live list, and its edits reach the level.
        context.AnimatedTextureSets.Add(new AnimatedTextureSet { Name = "Edited" });

        Assert.AreEqual(1, workspace.Level.Settings.AnimatedTextureSets.Count);

        workspace.Undo.Undo();

        Assert.AreEqual(2, closed);

        workspace.Undo.Redo();

        Assert.AreEqual(3, closed);

        // A change in place does not replace the settings.
        workspace.Get<LevelWadFiles>().AddLoaded([new ReferencedWad()], []);

        Assert.AreEqual(3, closed);

        context.Dispose();
        workspace.Get<LevelWadFiles>().RemoveAll();

        Assert.AreEqual(3, closed);
    }

    [TestMethod]
    public void MergedStaticMeshNamesResolveAgainstTheLiveSettingsAfterAReplacement()
    {
        using var workspace = Workspace.Create();
        var entry = new AutoStaticMeshMergeEntry(5, true, false, false, false, workspace.Level.Settings);

        workspace.Level.Settings.AutoStaticMeshMerges.Add(entry);
        AddTexture(workspace);

        // Replaces the settings object by a copy, then adds a wad with the static mesh to the copy in place.
        workspace.Get<LevelTextureFiles>().RemoveAll();

        workspace.Level.Settings.Wads.Add(CreateWadWithStatics(5));

        Assert.AreNotSame(entry, workspace.Level.Settings.AutoStaticMeshMerges[0]);
        AssertStaticMeshNameResolves(workspace);

        // The same after an undo and a redo, which also replace the settings.
        workspace.Undo.Undo();

        AssertStaticMeshNameResolves(workspace);

        workspace.Undo.Redo();

        AssertStaticMeshNameResolves(workspace);
    }

    [TestMethod]
    public void MergeEntriesThatAnUndoTakesOverFromTheLiveSettingsResolveAgainstTheRestoredSettings()
    {
        using var workspace = Workspace.Create();
        var settings = workspace.Level.Settings;

        settings.Wads.Add(CreateWadWithStatics(5, 6));
        settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(5, true, false, false, false, settings));

        // The settings that the step applies have no wad, so the names of the entries cannot resolve against them.
        workspace.Get<LevelWadFiles>().RemoveAll();

        // An edit in place after the step: the live list now differs from what the step applied, so the undo keeps it as it is.
        var added = new AutoStaticMeshMergeEntry(6, true, false, false, false, workspace.Level.Settings);

        workspace.Level.Settings.AutoStaticMeshMerges.Add(added);
        workspace.Undo.Undo();

        // The wad is back, and the entries that the undo took over from the live settings belong to the restored settings.
        Assert.AreEqual(1, workspace.Level.Settings.Wads.Count);
        Assert.AreEqual(2, workspace.Level.Settings.AutoStaticMeshMerges.Count);
        Assert.IsTrue(workspace.Level.Settings.AutoStaticMeshMerges.Contains(added));
        Assert.IsTrue(workspace.Level.Settings.AutoStaticMeshMerges.All(entry => !string.IsNullOrEmpty(entry.StaticMesh)));
    }

    // A wad that holds static meshes without any mesh data, for the names of merge entries.
    private static ReferencedWad CreateWadWithStatics(params uint[] ids)
    {
        var wad2 = new Wad2();

        foreach (var id in ids)
            wad2.Statics.Add(new WadStaticId(id), new WadStatic(new WadStaticId(id)));

        return InMemoryWad.Create(wad2);
    }

    private static void AssertStaticMeshNameResolves(Workspace workspace)
    {
        // The name is looked up in the wads of the settings that the entry belongs to, which must be the live settings.
        Assert.IsFalse(string.IsNullOrEmpty(workspace.Level.Settings.AutoStaticMeshMerges[0].StaticMesh));
    }

    // Wads

    [TestMethod]
    public void AddedWadsAndTheirCatalogsAreOneStepAndTheGameVersionSwitchIsPartOfIt()
    {
        using var files = new TempFiles();
        using var workspace = Workspace.Create();
        var settings = workspace.Level.Settings;
        var oldVersion = settings.GameVersion;

        settings.GameLevelFilePath = "Level.ten";

        var oldLevelPath = settings.GameLevelFilePath;
        var existing = new ReferencedWad();
        var existingCatalog = new ReferencedSoundCatalog();

        settings.Wads.Add(existing);
        settings.SoundCatalogs.Add(existingCatalog);

        var added = workspace.Get<LevelWadFiles>().Add(UndoTestSupport.Owner, [files.CreateWad("a.wad2", TRVersion.Game.TR3)]);

        Assert.AreEqual(1, added.Count);
        Assert.IsNotNull(added[0].Wad);
        AssertSame(workspace.Level.Settings.Wads, added[0], existing);
        Assert.AreNotEqual(oldVersion, workspace.Level.Settings.GameVersion);
        Assert.AreNotEqual(oldLevelPath, workspace.Level.Settings.GameLevelFilePath);

        workspace.Undo.Undo();

        AssertSame(workspace.Level.Settings.Wads, existing);
        AssertSame(workspace.Level.Settings.SoundCatalogs, existingCatalog);
        Assert.AreEqual(oldVersion, workspace.Level.Settings.GameVersion);
        Assert.AreEqual(oldLevelPath, workspace.Level.Settings.GameLevelFilePath);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();

        AssertSame(workspace.Level.Settings.Wads, added[0], existing);
        Assert.AreNotEqual(oldVersion, workspace.Level.Settings.GameVersion);
        Assert.IsFalse(workspace.Undo.RedoPossible);

        workspace.Undo.Undo();

        Assert.AreEqual(oldVersion, workspace.Level.Settings.GameVersion);
    }

    [TestMethod]
    public void AddedWadsWithCatalogsGoToTheFrontAndComeOffAgain()
    {
        using var workspace = Workspace.Create();
        var existing = new ReferencedWad();
        var existingCatalog = new ReferencedSoundCatalog();
        var wad = new ReferencedWad();
        var catalog = new ReferencedSoundCatalog();

        workspace.Level.Settings.Wads.Add(existing);
        workspace.Level.Settings.SoundCatalogs.Add(existingCatalog);

        workspace.Get<LevelWadFiles>().AddLoaded([wad], [catalog]);

        AssertSame(workspace.Level.Settings.Wads, wad, existing);
        AssertSame(workspace.Level.Settings.SoundCatalogs, catalog, existingCatalog);

        workspace.Undo.Undo();

        AssertSame(workspace.Level.Settings.Wads, existing);
        AssertSame(workspace.Level.Settings.SoundCatalogs, existingCatalog);

        workspace.Undo.Redo();

        AssertSame(workspace.Level.Settings.Wads, wad, existing);
        AssertSame(workspace.Level.Settings.SoundCatalogs, catalog, existingCatalog);
    }

    [TestMethod]
    public void RemovedWadsComeBackAsTheSameObjectsInTheSameOrder()
    {
        using var files = new TempFiles();
        using var workspace = Workspace.Create();
        var settings = workspace.Level.Settings;
        var first = new ReferencedWad(settings, files.CreateWad("first.wad2", TRVersion.Game.TombEngine));
        var second = new ReferencedWad(settings, files.CreateWad("second.wad2", TRVersion.Game.TombEngine));
        var catalog = new ReferencedSoundCatalog();
        var firstWad = first.Wad;
        var secondWad = second.Wad;

        settings.Wads.Add(first);
        settings.Wads.Add(second);
        settings.SoundCatalogs.Add(catalog);

        workspace.Get<LevelWadFiles>().RemoveAll();

        Assert.AreEqual(0, workspace.Level.Settings.Wads.Count);
        AssertSame(workspace.Level.Settings.SoundCatalogs, catalog);

        workspace.Undo.Undo();

        AssertSame(workspace.Level.Settings.Wads, first, second);
        AssertSame(workspace.Level.Settings.SoundCatalogs, catalog);
        Assert.AreSame(firstWad, first.Wad);
        Assert.AreSame(secondWad, second.Wad);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();

        Assert.AreEqual(0, workspace.Level.Settings.Wads.Count);

        workspace.Undo.Undo();

        AssertSame(workspace.Level.Settings.Wads, first, second);
    }

    [TestMethod]
    public void RemovingNoWadsPushesNothing()
    {
        using var workspace = Workspace.Create();

        workspace.Get<LevelWadFiles>().RemoveAll();
        workspace.Get<LevelTextureFiles>().RemoveAll();

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    // Imported geometry

    [TestMethod]
    public void AddedGeometryUndoesAndRedoes()
    {
        using var workspace = Workspace.Create();
        var existing = new ImportedGeometry();
        var geometry = new ImportedGeometry();

        workspace.Level.Settings.ImportedGeometries.Add(existing);

        workspace.Get<ImportedGeometryFiles>().AddLoaded(geometry).Dispose();

        AssertSame(workspace.Level.Settings.ImportedGeometries, existing, geometry);

        var events = new MessageLog(workspace);
        workspace.Undo.Undo();

        AssertSame(workspace.Level.Settings.ImportedGeometries, existing);
        Assert.IsTrue(events.OfType<LoadedImportedGeometriesChangedMessage>().Any());
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();

        AssertSame(workspace.Level.Settings.ImportedGeometries, existing, geometry);
    }

    [TestMethod]
    public void AddedGeometryAndItsFirstInstanceAreOneStep()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        var geometry = new ImportedGeometry();

        workspace.Get<ImportedGeometryFiles>().PlaceLoaded(geometry, new VectorInt2(2, 2));

        var instance = room.Objects.OfType<ImportedGeometryInstance>().Single();

        Assert.AreSame(geometry, instance.Model);
        AssertSame(workspace.Level.Settings.ImportedGeometries, geometry);

        workspace.Undo.Undo();

        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.AreEqual(0, workspace.Level.Settings.ImportedGeometries.Count);
        Assert.AreEqual(0, room.Objects.OfType<ImportedGeometryInstance>().Count());

        workspace.Undo.Redo();

        Assert.IsFalse(workspace.Undo.RedoPossible);
        AssertSame(workspace.Level.Settings.ImportedGeometries, geometry);
        Assert.AreSame(instance, room.Objects.OfType<ImportedGeometryInstance>().Single());
        Assert.AreSame(geometry, instance.Model);

        workspace.Undo.Undo();

        Assert.AreEqual(0, workspace.Level.Settings.ImportedGeometries.Count);
        Assert.AreEqual(0, room.Objects.OfType<ImportedGeometryInstance>().Count());

        workspace.Undo.Redo();

        Assert.AreSame(geometry, instance.Model);
    }

    [TestMethod]
    public void NewerAndOlderEntriesOfThePlacedInstanceStayValid()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        var geometry = new ImportedGeometry();
        var messages = new List<string>();

        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);

        workspace.Get<ImportedGeometryFiles>().PlaceLoaded(geometry, new VectorInt2(2, 2));

        var instance = room.Objects.OfType<ImportedGeometryInstance>().Single();

        // A newer step that holds the instance and its model.
        workspace.Undo.PushObjectPropertyChanged(instance);
        instance.Scale = 2.0f;

        workspace.Undo.Undo();
        workspace.Undo.Undo();

        Assert.AreEqual(0, room.Objects.OfType<ImportedGeometryInstance>().Count());

        workspace.Undo.Redo();
        workspace.Undo.Redo();

        Assert.AreEqual(0, messages.Count);
        Assert.AreSame(instance, room.Objects.OfType<ImportedGeometryInstance>().Single());
        Assert.AreSame(geometry, instance.Model);
        Assert.AreEqual(2.0f, instance.Scale);
    }

    [TestMethod]
    public void PlacingAGeometryThatIsLoadedAlreadyPushesOnlyTheInstance()
    {
        using var files = new TempFiles();
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        var file = files.CreateText("model.obj");
        var geometry = new ImportedGeometry();
        var info = ImportedGeometryInfo.Default;

        // The file is not a model, so the geometry fails to load, but its path is what the action matches.
        info.Path = file;
        workspace.Level.Settings.ImportedGeometryUpdate(geometry, info);
        workspace.Level.Settings.ImportedGeometries.Add(geometry);

        Assert.IsTrue(workspace.Get<ImportedGeometryFiles>().Place(UndoTestSupport.Owner, new VectorInt2(2, 2), file));

        var instance = room.Objects.OfType<ImportedGeometryInstance>().Single();

        Assert.AreSame(geometry, instance.Model);

        workspace.Undo.Undo();

        Assert.AreEqual(0, room.Objects.OfType<ImportedGeometryInstance>().Count());
        AssertSame(workspace.Level.Settings.ImportedGeometries, geometry);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void CloningAGeometryDoesNotShareItsTextureList()
    {
        using var files = new TempFiles();
        var geometry = new ImportedGeometry();
        var texture = new ImportedGeometryTexture(files.CreateImage("a.png"));

        geometry.Textures.Add(texture);

        var copy = geometry.Clone();

        geometry.Textures.Clear();

        AssertSame(copy.Textures, texture);
    }

    private static void AssertSame<T>(IList<T> actual, params T[] expected)
        where T : class
    {
        Assert.AreEqual(expected.Length, actual.Count, "The lists differ in length.");

        for (int i = 0; i < expected.Length; i++)
            Assert.AreSame(expected[i], actual[i], $"The objects at index {i} differ.");
    }

    private static LevelTexture AddTexture(Workspace workspace)
    {
        var texture = new LevelTexture();

        workspace.Level.Settings.Textures.Add(texture);
        return texture;
    }

    private static AnimatedTextureSet CreateAnimatedSet(string name, params LevelTexture[] textures)
        => new() { Name = name, Frames = [.. textures.Select(texture => new AnimatedTextureFrame { Texture = texture })] };

    private static void PaintFace(Room room, int x, int z, SectorFace face, Texture texture)
        => room.Sectors[x, z].SetFaceTexture(face, TextureAreaOf(texture));

    private static TextureArea TextureAreaOf(Texture texture)
        => new()
        {
            Texture = texture,
            TexCoord0 = new Vector2(0.0f, 0.0f),
            TexCoord1 = new Vector2(1.0f, 0.0f),
            TexCoord2 = new Vector2(1.0f, 1.0f),
            TexCoord3 = new Vector2(0.0f, 1.0f)
        };

    // A replacement of the file of a texture that has replaced the file and waits in the background, with undo blocked.
    // The context is the one of the thread that starts it, as on the thread of a window, so the push of the step goes there.
    private static PendingReload StartPendingReload(Workspace workspace, SynchronizationContext context, LevelTexture texture, string newPath)
    {
        var reload = new PendingReload();
        SynchronizationContext? previousContext = SynchronizationContext.Current;

        SynchronizationContext.SetSynchronizationContext(context);

        try
        {
            workspace.Get<ResourceReplacement>().Replace(UndoTestSupport.Owner, workspace.Level.Settings, texture, newPath, () =>
            {
                reload.Reached.Set();
                reload.Release.Wait(TimeSpan.FromSeconds(10));
            });
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }

        Assert.IsTrue(reload.Reached.Wait(TimeSpan.FromSeconds(10)));
        return reload;
    }

    private sealed class PendingReload : IDisposable
    {
        public ManualResetEventSlim Reached { get; } = new();

        public ManualResetEventSlim Release { get; } = new();

        // Lets the background work end and runs the push of the step on the calling thread, which is the thread of the editor.
        public void Finish(QueuedSynchronizationContext context)
        {
            Release.Set();
            Assert.IsTrue(context.RunPending(TimeSpan.FromSeconds(10)));
        }

        public void Dispose()
        {
            Release.Set();
            Reached.Dispose();
            Release.Dispose();
        }
    }

    // Files in a directory of their own, which is deleted with the object.
    private sealed class TempFiles : IDisposable
    {
        private readonly string _directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "te-resource-undo-" + Guid.NewGuid().ToString("N"))).FullName;

        public string CreateImage(string name)
        {
            var path = Path.Combine(_directory, name);

            ImageC.CreateNew(64, 64).SaveToFile(path);
            return path;
        }

        public string CreateText(string name)
        {
            var path = Path.Combine(_directory, name);

            File.WriteAllText(path, "not a model");
            return path;
        }

        public string CreateWad(string name, TRVersion.Game version)
        {
            var path = Path.Combine(_directory, name);

            Wad2Writer.SaveToFile(new Wad2 { GameVersion = version }, path);
            return path;
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(_directory, true);
            }
            catch (IOException)
            {
                // A file that is still open in the test host is left behind in the temporary directory.
            }
        }
    }
}
