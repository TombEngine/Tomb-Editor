using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TombEditor.AutoSave;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The texture and the items that extensions read and pick, and the notices of backups.
/// </summary>
[TestClass]
public sealed class LevelPicksTests
{
    [TestMethod]
    public void AnExtensionPicksATexture_AsThePanelDoes()
    {
        using var rig = new Rig();
        string file = Path.Combine(rig.Folder, "Walls.png");

        var texture = new LevelTexture(rig.Level.Settings, file);
        var picked = new PickedTexture(file) { Corner2 = new Vector2(32, 0), Corner3 = new Vector2(32, 32), Corner4 = new Vector2(0, 32), Blend = "Additive", IsDoubleSided = true };

        Assert.ThrowsException<ArgumentException>(() => rig.Extension.PickTexture(picked), "The level does not use the file.");
        rig.Level.Settings.Textures.Add(texture);
        Assert.ThrowsException<ArgumentException>(() => rig.Extension.PickTexture(picked), "The file is not loaded.");

        // Reading a picture file needs Windows.
        typeof(Texture).GetProperty(nameof(Texture.Image))!.SetValue(texture, ImageC.CreateNew(64, 64));
        Assert.IsNull(rig.Extension.Texture);

        rig.Extension.PickTexture(picked);
        Assert.AreEqual(
            new TextureArea { Texture = texture, TexCoord1 = new Vector2(32, 0), TexCoord2 = new Vector2(32, 32), TexCoord3 = new Vector2(0, 32), BlendMode = BlendMode.Additive, DoubleSided = true },
            rig.Picks.Texture);
        Assert.AreEqual(picked, rig.Extension.Texture);

        Assert.ThrowsException<ArgumentException>(() => rig.Extension.PickTexture(new PickedTexture(file + "x")));

        foreach (string blend in new[] { "Loud", "Normal, Additive", "0", " Normal" })
            Assert.ThrowsException<ArgumentException>(() => rig.Extension.PickTexture(new PickedTexture(file) { Blend = blend }), blend);

        Assert.AreEqual(picked, rig.Extension.Texture);

        rig.Extension.PickTexture(new PickedTexture((string?)null));
        Assert.AreEqual(TextureArea.Invisible, rig.Picks.Texture);
        rig.Extension.PickTexture(null);
        Assert.AreEqual(TextureArea.None, rig.Picks.Texture);
        Assert.AreEqual("Texture, Texture, Texture", rig.Heard);
    }

    [TestMethod]
    public void AnExtensionPicksItems_ThatTheLevelHas()
    {
        using var rig = new Rig();
        string file = Path.Combine(rig.Folder, "Arch.obj");
        var first = new ImportedGeometry();
        var second = new ImportedGeometry();

        rig.Level.Settings.ImportedGeometryUpdate(first, new ImportedGeometryInfo { Path = file, Name = "Arch" });
        rig.Level.Settings.ImportedGeometryUpdate(second, new ImportedGeometryInfo { Path = file, Name = "Small arch", Scale = 0.5f });
        rig.Level.Settings.ImportedGeometries.AddRange([first, second]);

        rig.Picks.ChooseItems([new WadMoveable(new WadMoveableId(7)), new WadStatic(new WadStaticId(5)), second]);

        IReadOnlyList<PickedItem> items = rig.Extension.Items;

        CollectionAssert.AreEqual(new WadSlot?[] { new WadSlot(WadObjectKind.Moveable, 7), new WadSlot(WadObjectKind.Static, 5), null }, items.Select(static item => item.Slot).ToArray());
        Assert.AreEqual(new PickedItem { GeometryFile = file, Name = "Small arch" }, items[2]);

        Assert.ThrowsException<ArgumentException>(() => rig.Extension.PickItems([items[0]]), "No wad of the level has the object.");
        rig.Extension.PickItems([items[2]]);
        Assert.AreSame(second, rig.Picks.ChosenItems.Single());
        rig.Extension.PickItems([]);
        Assert.AreEqual(0, rig.Picks.ChosenItems.Count);
        Assert.AreEqual("Items, Items, Items", rig.Heard);
    }

    [TestMethod]
    public void AnotherLevel_BringsItsOwnPicks()
    {
        using var rig = new Rig();

        rig.Extension.PickTexture(new PickedTexture((string?)null));
        LevelSession next = rig.Sessions.Open(Level.CreateSimpleLevel());
        rig.Messenger.Send(new LevelOpenedMessage(rig.Level, [], next));

        Assert.IsNull(rig.Extension.Texture);
        StringAssert.EndsWith(rig.Heard, "Texture, Items");
    }

    [TestMethod]
    public void ABackup_IsToldWithItsFileOrItsFailure()
    {
        var messenger = new WeakReferenceMessenger();
        using var backups = new LevelBackups(messenger, new ExtensionNotices(new SilentMessages()));
        var time = new DateTime(2026, 5, 4, 3, 2, 1, DateTimeKind.Local);
        var heard = new List<object>();

        backups.Written += Hear;
        backups.Failed += Hear;

        messenger.Send(new AutoSaveCompletedMessage("Backup.prj2", time, null));
        messenger.Send(new AutoSaveCompletedMessage(string.Empty, time, new IOException("No disk.")));

        CollectionAssert.AreEqual(new object[] { new LevelBackup("Backup.prj2", time), new LevelBackupFailure("No disk.") }, heard);

        Task Hear(object notice)
        {
            heard.Add(notice);

            return Task.CompletedTask;
        }
    }

    private sealed class Rig : IDisposable
    {
        private readonly ServiceProvider _services;
        private readonly LevelPicks _extension;
        private readonly List<string> _heard = [];

        public Rig()
        {
            _services = new ServiceCollection().AddTombEditorMessenger().AddLevelSessionServices().BuildServiceProvider();
            Sessions = _services.GetRequiredService<ILevelSessionHost>();
            Messenger = _services.GetRequiredService<IMessenger>();
            Level = Level.CreateSimpleLevel();
            Picks = Sessions.Open(Level).Services.GetRequiredService<IPickService>();
            _extension = new LevelPicks(Sessions, _services.GetRequiredService<ICurrent<IPickService>>(), Messenger, new ExtensionNotices(new SilentMessages()));
            _extension.TextureChanged += _ => Hear("Texture");
            _extension.ItemsChanged += _ => Hear("Items");

            Task Hear(string what)
            {
                _heard.Add(what);

                return Task.CompletedTask;
            }
        }

        public string Folder { get; } = Directory.CreateTempSubdirectory("level-picks-").FullName;

        public ILevelSessionHost Sessions { get; }

        public IMessenger Messenger { get; }

        public Level Level { get; }

        public IPickService Picks { get; }

        public ILevelPicks Extension => _extension;

        public string Heard => string.Join(", ", _heard);

        public void Dispose()
        {
            _extension.Dispose();
            _services.Dispose();
            Directory.Delete(Folder, true);
        }
    }

    private sealed class SilentMessages : IExtensionMessages
    {
        public void Show(string text, MessageKind kind = MessageKind.Information)
        { }
    }
}
