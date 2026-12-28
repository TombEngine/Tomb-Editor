using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using TestSupport;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>The wads, sound catalogs, textures and imported geometry of a level, which are read while the loader reads the rooms.</summary>
[TestClass]
public class LevelResourceLoadingTests
{
    private const int TextureCount = 12;

    // Large enough that the wads, which come after the textures, are not read yet when the rooms are.
    private const int TextureWidth = 1024;

    private string _folder = string.Empty;

    private string LevelPath => Path.Combine(_folder, "level.prj2");

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("te-level-resources-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void AnOpenedLevelHasEveryResourceAndEveryReasonOfAMissingOne()
    {
        SaveLevel();
        File.WriteAllText(Path.Combine(_folder, "damaged.png"), "This is no picture.");

        LevelSettings settings = Load(new CollectingProgressReporter(), CancellationToken.None).Settings;

        Assert.AreEqual(TextureCount + 2, settings.Textures.Count);

        for (int i = 0; i < TextureCount; i++)
        {
            Assert.IsNull(settings.Textures[i].LoadException);
            Assert.AreEqual((TextureWidth, GetHeight(i)), (settings.Textures[i].Image.Width, settings.Textures[i].Image.Height));
        }

        // The type of the error depends on the decoder of the system.
        Assert.IsNotNull(settings.Textures[TextureCount].LoadException);
        Assert.IsInstanceOfType(settings.Textures[TextureCount + 1].LoadException, typeof(FileNotFoundException));

        Assert.IsTrue(settings.Wads[0].Wad.SpriteSequences.ContainsKey(new WadSpriteSequenceId(WadFixture.SpriteSequenceId)));
        Assert.IsTrue(settings.Wads[1].Wad.SpriteSequences.ContainsKey(new WadSpriteSequenceId(WadFixture.SourceSpriteSequenceId)));
        Assert.IsNull(settings.Wads[2].Wad);
        Assert.IsNotNull(settings.Wads[2].LoadException);

        Assert.AreEqual(1, settings.SoundCatalogs[0].Sounds.SoundInfos.Count);

        Assert.IsNotNull(settings.ImportedGeometries[0].LoadedModel, settings.ImportedGeometries[0].LoadException?.Message);
        Assert.IsNull(settings.ImportedGeometries[1].LoadedModel);
        Assert.IsNotNull(settings.ImportedGeometries[1].LoadException);
    }

    // Such a file has only the number of the sprite, counted through all wads.
    [TestMethod]
    public void ASpriteOfAnOldFileIsFoundInTheWads()
    {
        SaveLevel();
        ReplaceSpriteByOldOne(spriteNumber: 2);

        Level level = Load(new CollectingProgressReporter(), CancellationToken.None);
        SpriteInstance sprite = level.Rooms[0].Objects.OfType<SpriteInstance>().Single();

        Assert.AreEqual(((int)WadFixture.SourceSpriteSequenceId, 0), (sprite.Sequence, sprite.Frame));
        Assert.IsFalse(level.HasDamagedData);
    }

    [TestMethod]
    public void ACancelledOpeningEndsAndLeavesNoFileOpen()
    {
        SaveLevel();
        using var cancel = new CancellationTokenSource();

        Assert.ThrowsException<OperationCanceledException>(() => Load(new CancellingReporter(cancel, "Loading rooms"), cancel.Token));

        foreach (string file in Directory.GetFiles(_folder))
            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
    }

    [TestMethod]
    public void ACancelledLoadingThatNobodyWaitedForLeavesNoForgottenError()
    {
        using var cancel = new CancellationTokenSource();
        bool isForgotten = false;

        cancel.Cancel();

        // The event is one for the whole program, and other tests run beside this one.
        void Watch(object? sender, UnobservedTaskExceptionEventArgs e)
            => isForgotten |= e.Exception.Flatten().InnerExceptions.OfType<OperationCanceledException>().Any(exception => exception.CancellationToken == cancel.Token);

        TaskScheduler.UnobservedTaskException += Watch;

        try
        {
            StartAndDispose(cancel.Token);

            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= Watch;
        }

        Assert.IsFalse(isForgotten);
    }

    // A call of its own, so that nothing holds the loading when the garbage is collected.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void StartAndDispose(CancellationToken cancelToken)
    {
        using var loading = new LevelResourceLoading(new LevelSettings(), cancelToken);
        loading.Start();
    }

    private static int GetHeight(int texture) => 512 * (texture + 1);

    private Level Load(IProgressReporter progressReporter, CancellationToken cancelToken)
        => Prj2Loader.LoadFromPrj2(LevelPath, progressReporter, cancelToken, new Prj2Loader.Settings());

    // The last wad, texture and geometry have no file, and neither has the texture before the last.
    private void SaveLevel()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        builder.AddRoom("Room", 5, 5, slot: 0).Add(new SpriteInstance { Sequence = 1, Frame = 1 });

        LevelSettings settings = builder.Level.Settings;
        settings.LevelFilePath = LevelPath;

        for (int i = 0; i < TextureCount; i++)
        {
            string path = Path.Combine(_folder, $"texture{i}.png");
            ImageC.CreateNew(TextureWidth, GetHeight(i)).SaveToFile(path);
            settings.Textures.Add(new LevelTexture(settings, path));
        }

        settings.Textures.Add(new LevelTexture(settings, Path.Combine(_folder, "damaged.png")));
        settings.Textures.Add(new LevelTexture(settings, Path.Combine(_folder, "missing.png")));

        Wad2Writer.SaveToFile(WadFixture.Create(), Path.Combine(_folder, "first.wad2"));
        Wad2Writer.SaveToFile(WadFixture.CreateSource(), Path.Combine(_folder, "second.wad2"));

        foreach (string wad in (string[])["first.wad2", "second.wad2", "missing.wad2"])
            settings.Wads.Add(new ReferencedWad(settings, Path.Combine(_folder, wad)));

        string catalog = Path.Combine(_folder, "sounds.xml");
        WadSounds.SaveToXml(catalog, new WadSounds([new WadSoundInfo(3) { Name = "SOUND" }]));
        settings.SoundCatalogs.Add(new ReferencedSoundCatalog(settings, catalog));

        File.WriteAllText(Path.Combine(_folder, "model.obj"), "mtllib model.mtl\nv 0 0 0\nv 1 0 0\nv 0 1 0\nvt 0 0\nvt 1 0\nvt 0 1\nusemtl red\nf 1/1 2/2 3/3\n");

        File.WriteAllText(Path.Combine(_folder, "model.mtl"), "newmtl red\nmap_Kd texture0.png\n");

        foreach (string model in (string[])["model.obj", "missing.obj"])
        {
            var geometry = new ImportedGeometry();
            settings.ImportedGeometryUpdate(geometry, new ImportedGeometryInfo(Path.Combine(_folder, model), new IOGeometrySettings()));
            settings.ImportedGeometries.Add(geometry);
        }

        Prj2Writer.SaveToPrj2(LevelPath, builder.Build());
    }

    // The old chunk is as long as the one of today, and its name is a letter shorter. The loader skips what is left at the end of a chunk.
    private void ReplaceSpriteByOldOne(ushort spriteNumber)
    {
        const int PositionBytes = 3 * sizeof(float);

        byte[] file = File.ReadAllBytes(LevelPath);
        int start = file.AsSpan().IndexOf("\u0006TeSpr3"u8);

        Assert.IsTrue(start >= 0, "The sprite of the room is in the file.");

        Span<byte> chunk = file.AsSpan(start);
        byte size = chunk[7];
        int objectIdBytes = size - PositionBytes - 2 * sizeof(int) - 3 * sizeof(float);
        byte[] body = chunk.Slice(8, objectIdBytes + PositionBytes).ToArray();

        chunk[0] = 5;
        chunk[6] = (byte)(size + 1);
        body.CopyTo(chunk[7..]);
        BitConverter.TryWriteBytes(chunk[(7 + body.Length)..], spriteNumber);

        File.WriteAllBytes(LevelPath, file);
    }

    private sealed class CancellingReporter(CancellationTokenSource cancel, string message) : IProgressReporter
    {
        public void ReportInfo(string text)
        {
            if (text == message)
                cancel.Cancel();
        }

        public void ReportWarn(string text) { }

        public void ReportProgress(float progress, string text) { }

        public void RaiseDialog(IDialogDescription description) { }
    }
}
