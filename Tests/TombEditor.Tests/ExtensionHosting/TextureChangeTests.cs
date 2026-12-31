using Microsoft.Extensions.DependencyInjection;
using System.IO;
using TestSupport;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// An extension reads the textures of the open level and changes their files, which the user is asked for.
/// </summary>
[TestClass]
public sealed class TextureChangeTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("textures").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public async Task AChangeThatTheUserAllows_IsInTheFileAndInTheLevel()
    {
        using var rig = new LevelEditRig();
        ILevelTextures textures = rig.Services.GetForExtension<ILevelTextures>();
        LevelTexture texture = AddTexture(rig);
        var undoBefore = rig.Workspace.Undo.Bridge.NewestUndoStep;
        var notices = rig.Services.GetRequiredService<ExtensionNotices>();
        var authors = new List<string?>();
        TextureChange change = await CreateChangeAsync(textures, texture);

        rig.Extension.Changed += _ =>
        {
            authors.Add(notices.Author);
            return Task.CompletedTask;
        };

        long revision = rig.Extension.Revision;

        Assert.AreEqual(new TextureOutcome(OutcomeKind.Done), await textures.ChangeAsync(change));
        StringAssert.Contains(rig.Messages.Questions.Single(), change.File);
        StringAssert.Contains(rig.Messages.Questions.Single(), " 16 ");
        Assert.AreEqual(change.After, await textures.ReadAsync(change.File, 8, 8, 4, 4));
        Assert.AreEqual(change.After, await ReadFileAsync(change));
        Assert.IsTrue(rig.Extension.Revision > revision);
        Assert.IsNotNull(authors.Single(), "The extension learns that the change is its own.");
        Assert.AreSame(undoBefore, rig.Workspace.Undo.Bridge.NewestUndoStep);

        // The picture before puts it back.
        Assert.AreEqual(OutcomeKind.Done, (await textures.ChangeAsync(change with { Before = change.After, After = change.Before })).Kind);
        Assert.AreEqual(change.Before, await ReadFileAsync(change));

        Assert.AreEqual(OutcomeKind.Unchanged, (await textures.ChangeAsync(change with { After = change.Before })).Kind);
        Assert.AreEqual(2, rig.Messages.Questions.Count);
    }

    [TestMethod]
    public async Task ARefusedChange_LeavesTheFile()
    {
        using var rig = new LevelEditRig();
        ILevelTextures textures = rig.Services.GetForExtension<ILevelTextures>();
        LevelTexture texture = AddTexture(rig);
        TextureChange change = await CreateChangeAsync(textures, texture);
        byte[] before = File.ReadAllBytes(change.File);
        long revision = rig.Extension.Revision;

        rig.Messages.Answer = static () => false;
        await AssertRefusedAsync(RefusalKind.Declined, change);
        Assert.AreEqual(1, rig.Messages.Questions.Count);
        rig.Messages.Answer = static () => true;

        await AssertRefusedAsync(RefusalKind.NotPossible, change with { File = change.File + ".png" });
        await AssertRefusedAsync(RefusalKind.Changed, change with { X = 9, Before = change.After });

        rig.User.IsWindowOpen = true;
        await AssertRefusedAsync(RefusalKind.Busy, change);
        rig.User.IsWindowOpen = false;
        rig.User.IsDragging = true;
        await AssertRefusedAsync(RefusalKind.Busy, change);
        rig.User.IsDragging = false;

        using (var canceled = new CancellationTokenSource())
        {
            canceled.Cancel();
            await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => textures.ChangeAsync(change, canceled.Token));
        }

        await Assert.ThrowsExceptionAsync<ArgumentException>(() => textures.ChangeAsync(change with { After = new ExtensionPicture(1, 1, new byte[4]) }));
        Assert.AreEqual(1, rig.Messages.Questions.Count, "The user is asked for what can be done only.");
        Assert.AreEqual(revision, rig.Extension.Revision);

        // The file changes while the question is open.
        byte[] other = [];

        rig.Messages.Answer = () =>
        {
            ImageC image = ImageC.FromFile(change.File);

            image.SetPixel(0, 0, 1, 2, 3);
            image.SaveToFile(change.File);
            other = File.ReadAllBytes(change.File);

            return true;
        };

        TextureOutcome outcome = await textures.ChangeAsync(change);
        Assert.AreEqual(RefusalKind.Changed, outcome.Refusal);
        CollectionAssert.AreEqual(other, File.ReadAllBytes(change.File));

        async Task AssertRefusedAsync(RefusalKind kind, TextureChange refused)
        {
            TextureOutcome outcome = await textures.ChangeAsync(refused);

            Assert.AreEqual((OutcomeKind.Refused, kind), (outcome.Kind, outcome.Refusal));
            Assert.IsFalse(string.IsNullOrEmpty(outcome.Reason) || outcome.Reason.Contains("TextureFile", StringComparison.Ordinal), outcome.Reason);
            CollectionAssert.AreEqual(before, File.ReadAllBytes(change.File));
        }
    }

    [TestMethod]
    public async Task ALevelThatOpensMeanwhile_GetsNothing()
    {
        using var rig = new LevelEditRig();
        ILevelTextures textures = rig.Services.GetForExtension<ILevelTextures>();
        LevelTexture texture = AddTexture(rig);
        TextureChange change = await CreateChangeAsync(textures, texture);
        byte[] before = File.ReadAllBytes(change.File);
        TextureOutcome? outcome = null;

        // Work that began in the level that was open then.
        await rig.Edits.RunGroupAsync("Adjust", async () =>
        {
            Level other = Level.CreateSimpleLevel();

            other.Settings.Textures.Add(new LevelTexture(other.Settings, change.File));
            rig.Services.GetRequiredService<ILevelSessionHost>().Open(other);
            outcome = await textures.ChangeAsync(change);
        });

        Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NothingOpen), (outcome!.Kind, outcome.Refusal));
        Assert.AreEqual(0, rig.Messages.Questions.Count);
        CollectionAssert.AreEqual(before, File.ReadAllBytes(change.File));
    }

    [TestMethod]
    public async Task ASettingThatTheUserChangesWhileTheFileIsReadAgain_Stays()
    {
        using var rig = new LevelEditRig();
        LevelTexture texture = AddTexture(rig);
        TextureChange change = await CreateChangeAsync(rig.Services.GetForExtension<ILevelTextures>(), texture);
        var thread = new WaitingDispatcher();
        var textures = ActivatorUtilities.CreateInstance<LevelTexturePixels>(rig.Services, ExtensionServiceAccess.Describe("Test"), thread);
        Task<TextureOutcome> changing = textures.ChangeAsync(change);

        // The texture is found, the user is asked, and the file is read again.
        for (int i = 0; i < 3; i++)
            await thread.RunNextAsync();

        Assert.AreEqual(1, rig.Messages.Questions.Count);
        texture.SetReplaceMagentaWithTransparency(rig.Level.Settings, false);

        Assert.AreEqual(OutcomeKind.Done, (await thread.RunUntilDoneAsync(changing)).Kind);
        Assert.AreEqual((byte)255, texture.Image.GetPixel(63, 0).A, "Magenta is not transparent any more.");
        Assert.AreEqual((byte)128, texture.Image.GetPixel(8, 8).R);
    }

    [TestMethod]
    public async Task APartIsRead_AsTheLevelShowsIt()
    {
        using var rig = new LevelEditRig();
        ILevelTextures textures = rig.Services.GetForExtension<ILevelTextures>();
        string file = AddTexture(rig).AbsolutePath;

        ExtensionPicture part = (await textures.ReadAsync(file, 62, 63, 2, 1))!;

        CollectionAssert.AreEqual(new byte[] { 62, 63, 9, 255, 0, 0, 0, 0 }, part.Pixels.ToArray(), "Magenta is transparent.");
        Assert.IsNull(await textures.ReadAsync(file, 63, 0, 2, 1));
        Assert.IsNull(await textures.ReadAsync(file, -1, 0, 1, 1));
        Assert.IsNull(await textures.ReadAsync(file + "x", 0, 0, 1, 1));
        await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => textures.ReadAsync(file, 0, 0, 0, 1));
        await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => textures.ReadAsync(file, 0, 0, 2049, 2048));
        await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => textures.ReadAsync(file, 0, 0, int.MaxValue, int.MaxValue));
    }

    private LevelTexture AddTexture(LevelEditRig rig)
    {
        ImageC image = ImageC.CreateNew(64, 64);

        for (int i = 0; i < 64 * 64; i++)
            image.SetPixel(i % 64, i / 64, i % 64 == 63 ? new ColorC(255, 0, 255, 255) : new ColorC((byte)(i % 64), (byte)(i / 64), 9, 255));

        string file = Path.Combine(_folder, "page.png");
        image.SaveToFile(file);

        var texture = new LevelTexture(rig.Level.Settings, file);

        rig.Level.Settings.Textures.Add(texture);

        return texture;
    }

    private static async Task<TextureChange> CreateChangeAsync(ILevelTextures textures, LevelTexture texture)
    {
        ExtensionPicture before = (await textures.ReadAsync(texture.AbsolutePath, 8, 8, 4, 4))!;

        return new TextureChange(texture.AbsolutePath, 8, 8, before, new ExtensionPicture(4, 4, Enumerable.Repeat((byte)128, 64).ToArray()));
    }

    private static async Task<ExtensionPicture> ReadFileAsync(TextureChange change)
    {
        using var other = new LevelEditRig();

        other.Level.Settings.Textures.Add(new LevelTexture(other.Level.Settings, change.File));

        return (await other.Services.GetForExtension<ILevelTextures>().ReadAsync(change.File, change.X, change.Y, change.After.Width, change.After.Height))!;
    }
}
