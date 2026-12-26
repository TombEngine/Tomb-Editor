using System.IO;
using TestSupport;
using TombEditor.Commands;
using TombEditor.LevelResources;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.LevelResources;

/// <summary>
/// The actions of the menu and the panels that load, remove, read again and replace the wads, the sound catalogs and the models of a level: what each asks and in which order, what every answer does, and what stays
/// in the level when a file is missing or damaged.
/// </summary>
/// <remarks>The goldens are the files of <c>LevelResources/Goldens</c>.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class LevelResourceActionsTests
{
    [TestMethod]
    public void AddWads()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("LevelResources");

            Add(log, "no file", [], static _ => []);
            Add(log, "a wad with the catalog beside it", [], static s =>
            {
                s.CreateSounds("a.xml");
                return [s.CreateWad("a.wad2")];
            });
            Add(log, "a wad with a damaged catalog beside it", [], static s =>
            {
                s.CreateText("a.xml");
                return [s.CreateWad("a.wad2")];
            });
            Add(log, "a wad with a path of the level folder", [], static s =>
            {
                s.Settings.LevelFilePath = s.PathOf("level.prj2");
                s.CreateSounds("a.xml");
                return [s.Settings.MakeRelative(s.CreateWad("a.wad2"), VariableType.LevelDirectory)];
            });
            Add(log, "two wads go before the others", [], static s =>
            {
                s.Settings.Wads.Add(new ReferencedWad(s.Settings, s.CreateWad("old.wad2")));
                return [s.CreateWad("a.wad2"), s.CreateWad("b.wad2")];
            });
            Add(log, "a wad of another game", [], static s => [s.CreateWad("a.wad2", TRVersion.Game.TR3)]);
            Add(log, "a wad of TR4 when new levels are for TRNG", [], static s =>
            {
                s.Editor.Settings.SetAsync(GeneralSettings.DefaultGameVersion, TRVersion.Game.TRNG).Wait();
                return [s.CreateWad("a.wad2", TRVersion.Game.TR4)];
            });
            Add(log, "wads of two games", [], static s => [s.CreateWad("a.wad2", TRVersion.Game.TR3), s.CreateWad("b.wad2", TRVersion.Game.TR2)]);

            foreach (string answer in new[] { "Retry", "Cancel", "X" })
                Add(log, $"one missing wad: {answer}", answer == "Retry" ? ["Retry", "Cancel"] : [answer], static s => [s.PathOf("a.wad2")]);

            foreach (string answer in new[] { "Retry", "Ignore", "Abort", "X" })
            {
                Add(log, $"a damaged wad with its catalog and a good wad: {answer}", answer == "Retry" ? ["Retry", "Abort"] : [answer], static s =>
                {
                    s.CreateSounds("a.xml");
                    return [s.CreateText("a.wad2"), s.CreateWad("b.wad2")];
                });
            }

            Add(log, "two missing wads: Ignore", ["Ignore", "Ignore"], static s => [s.PathOf("a.wad2"), s.PathOf("b.wad2")]);
            log.Verify();
        });

    [TestMethod]
    public void RemoveAndReadAgain()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("LevelResources");

            foreach (string answer in new[] { "Yes", "No", "X" })
                log.Write($"remove two wads: {answer}", [answer], AddTwoWads, static s => Run(s, "RemoveWads"));

            log.Write("remove no wads", ["Yes"], static _ => { }, static s => Run(s, "RemoveWads"));
            log.Write("read the wads again, of which one was deleted", [], static s =>
            {
                AddTwoWads(s);
                File.Delete(s.PathOf("a.wad2"));
            }, static s => Run(s, "ReloadWads"));
            log.Write("read the sound catalogs again, of which one was deleted", [], static s =>
            {
                s.Settings.SoundCatalogs.Add(new ReferencedSoundCatalog(s.Settings, s.CreateSounds("a.xml")));
                s.Settings.SoundCatalogs.Add(new ReferencedSoundCatalog(s.Settings, s.CreateSounds("b.xml")));
                File.Delete(s.PathOf("b.xml"));
            }, static s => Run(s, "ReloadSounds"));
            log.Verify();
        });

    [TestMethod]
    public void AddModels()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("LevelResources");

            foreach (string answer in new[] { "OK", "Cancel", "X" })
            {
                log.Write($"add a model: {answer}", [answer], static _ => { },
                    static s => $"{s.Editor.Service<ImportedGeometryFiles>().Add(UndoTestSupport.Owner, s.CreateModel("a.obj")) is not null} {Preset(s)}");
                log.Write($"place a model: {answer}", [answer], static _ => { }, static s => Place(s, s.CreateModel("a.obj")));
            }

            log.Write("add a damaged model", ["OK"], static _ => { }, static s => s.Editor.Service<ImportedGeometryFiles>().Add(UndoTestSupport.Owner, s.CreateText("a.obj"))?.LoadException?.GetType().Name);
            log.Write("place a missing model", [], static _ => { }, static s => Place(s, s.PathOf("a.obj")));
            log.Write("place a model of the level", [], static s => AddModel(s, s.CreateModel("a.obj")), static s => Place(s, s.PathOf("A.OBJ")));
            log.Write("place a model of a level with a file", ["OK"], static s =>
            {
                s.Settings.LevelFilePath = s.PathOf("level.prj2");
                AddModel(s, s.CreateModel("a.obj"));
            }, static s => Place(s, s.PathOf("a.obj")));
            log.Verify();
        });

    [TestMethod]
    public void ReplaceFiles()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("LevelResources");

            Replace(log, "a wad", [], static s => s.CreateWad("new/a.wad2"), static s => AddWad(s, "a.wad2"));
            Replace(log, "a texture", [], static s => s.CreateImage("new/a.png"), static s => AddTexture(s, "a.png"));
            Replace(log, "a sound catalog", [], static s => s.CreateSounds("new/a.xml"), static s => AddSounds(s, "a.xml"));
            Replace(log, "a model", [], static s => s.CreateModel("new/a.obj"), static s => AddModel(s, s.PathOf("a.obj")));
            Replace(log, "a wad by a damaged file", [], static s => s.CreateText("new/a.wad2"), static s => AddWad(s, "a.wad2"));

            foreach (string answer in new[] { "Yes", "No", "X" })
            {
                Replace(log, $"a wad when two others are found beside it: {answer}", [answer], static s =>
                {
                    s.CreateWad("new/b.wad2");
                    s.CreateWad("new/c.wad2");
                    return s.CreateWad("new/a.wad2");
                }, static s => AddWad(s, "a.wad2"), static s => AddWad(s, "b.wad2"), static s => AddWad(s, "c.wad2"), static s => AddWad(s, "nowhere.wad2"));
            }

            Replace(log, "a model when another is found beside it", ["Yes"], static s =>
            {
                s.CreateModel("new/b.obj");
                return s.CreateModel("new/a.obj");
            }, static s => AddModel(s, s.PathOf("a.obj")), static s => AddModel(s, s.PathOf("b.obj")));
            Replace(log, "a wad when a loaded one has a file beside it", [], static s =>
            {
                s.CreateWad("new/b.wad2");
                return s.CreateWad("new/a.wad2");
            }, static s => AddWad(s, "a.wad2"), static s =>
            {
                s.CreateWad("b.wad2");
                return AddWad(s, "b.wad2");
            });

            log.Write("a wad of a copy of the settings", [], static s => AddWad(s, "a.wad2"), static s =>
            {
                LevelSettings copy = s.Settings.Clone();
                bool replaced = false;

                Directory.CreateDirectory(s.PathOf("new"));
                s.Editor.Service<ResourceReplacement>().Replace(UndoTestSupport.Owner, copy, copy.Wads[0], s.CreateWad("new/a.wad2"), () => replaced = true);

                while (!Volatile.Read(ref replaced))
                    ShownView.Pump();

                return Path.GetRelativePath(s.Folder, copy.Wads[0].Path);
            });
            log.Verify();
        });

    private static void Add(FileActionLog log, string title, string[] answers, Func<FileActionScenario, string[]> create)
    {
        string[] paths = [];

        log.Write(title, answers, s => paths = create(s), s => $"{s.Editor.Service<LevelWadFiles>().Add(UndoTestSupport.Owner, paths).Count} wads");
    }

    // Replaces the file of the first resource. The files are made after the resources were looked for, so the resources without an older file are missing.
    private static void Replace(FileActionLog log, string title, string[] answers, Func<FileActionScenario, string> create, params Func<FileActionScenario, IReloadableResource>[] resources)
        => log.Write(title, answers, s =>
        {
            foreach (Func<FileActionScenario, IReloadableResource> add in resources)
                add(s);

            Directory.CreateDirectory(s.PathOf("new"));
        }, s =>
        {
            IReloadableResource first = new IEnumerable<IReloadableResource>[] { s.Settings.Wads, s.Settings.Textures, s.Settings.SoundCatalogs, s.Settings.ImportedGeometries }.SelectMany(static list => list).First();

            return s.Editor.Service<ResourceReplacement>().Replace(UndoTestSupport.Owner, s.Settings, first, create(s));
        });

    private static void AddTwoWads(FileActionScenario s)
    {
        s.CreateWad("a.wad2");
        s.CreateWad("b.wad2");
        AddWad(s, "a.wad2");
        AddWad(s, "b.wad2");
    }

    private static ReferencedWad AddWad(FileActionScenario s, string name)
    {
        s.Settings.Wads.Add(new ReferencedWad(s.Settings, s.PathOf(name)));
        return s.Settings.Wads[^1];
    }

    private static LevelTexture AddTexture(FileActionScenario s, string name)
    {
        s.Settings.Textures.Add(new LevelTexture(s.Settings, s.PathOf(name)));
        return s.Settings.Textures[^1];
    }

    private static ReferencedSoundCatalog AddSounds(FileActionScenario s, string name)
    {
        s.Settings.SoundCatalogs.Add(new ReferencedSoundCatalog(s.Settings, s.PathOf(name)));
        return s.Settings.SoundCatalogs[^1];
    }

    private static ImportedGeometry AddModel(FileActionScenario s, string path)
    {
        var geometry = new ImportedGeometry();

        s.Settings.ImportedGeometryUpdate(geometry, ImportedGeometryInfo.Default with { Path = s.Settings.MakeRelative(path, VariableType.LevelDirectory) });
        s.Settings.ImportedGeometries.Add(geometry);
        return geometry;
    }

    private static string Place(FileActionScenario s, string file)
    {
        bool isPlaced = s.Editor.Service<ImportedGeometryFiles>().Place(UndoTestSupport.Owner, new VectorInt2(2, 3), file);

        return $"{isPlaced} {Preset(s)}, placed: {string.Join(" ", s.Editor.SelectedRoom.Objects.OfType<ImportedGeometryInstance>().Select(static placed => $"{placed.Position} {placed.Model?.Info.Path}"))}";
    }

    private static string Preset(FileActionScenario s)
        => $"preset '{s.Editor.Settings.Get(UiStateSettings.GeometryImportPreset)}'";

    private static object? Run(FileActionScenario s, string command)
    {
        CommandHandler.GetCommand(command).Execute(new CommandArgs(UndoTestSupport.Owner, s.Editor.Service<LevelSession>()));
        return null;
    }
}
