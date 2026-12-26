using TestSupport;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Objects;
using TombEditor.Features.Dialogs;
using TombEditor.Features.Dialogs.Moveable;
using TombEditor.Features.Dialogs.ReplaceObject;
using TombEditor.Features.Dialogs.Transform;
using TombEditor.Features.DockableViews.ContentBrowser;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    // The objects of the level, each made anew for a question.
    private static readonly (string Name, Func<ObjectInstance> Create)[] s_objects =
    [
        ("moveable", static () => new MoveableInstance { WadObjectId = new WadMoveableId(10) }), ("static mesh", static () => new StaticInstance { WadObjectId = new WadStaticId(3) }),
        ("camera", static () => new CameraInstance()), ("flyby camera", static () => new FlybyCameraInstance { Sequence = 9 }), ("sink", static () => new SinkInstance()),
        ("sound source", static () => new SoundSourceInstance()), ("room sprite", static () => new SpriteInstance()), ("imported geometry", static () => new ImportedGeometryInstance()),
        ("light", static () => new LightInstance(LightType.Point)), ("fog bulb", static () => new LightInstance(LightType.FogBulb)), ("box volume", static () => new BoxVolumeInstance()),
        ("sphere volume", static () => new SphereVolumeInstance()), ("memo", static () => new MemoInstance())
    ];

    private static readonly string[] s_addedKinds = ["camera", "flybyCamera", "sprite", "sink", "memo", "ghostBlock", "soundSource", "boxVolume", "sphereVolume", "moveable", "static"];

    private static readonly RectangleInt2 s_oneSector = new(6, 2, 6, 2);

    private static void AskAboutObjects(EngineTable table, EngineBench bench)
    {
        table.Section("Objects");

        foreach (string kind in s_addedKinds)
            table.Ask($"objects.add {kind}", engine => bench.Open(engine, static settings => AddItems(settings)).Command("objects.add", new { room = 0, x = 6, z = 2, kind, itemId = ItemOf(kind) }));

        foreach ((string name, Func<ObjectInstance> create) in s_objects)
        {
            table.Ask($"Edit object: {name}", engine =>
            {
                var instance = bench.Open(engine).Place((PositionBasedObjectInstance)create());

                return bench.Do(() => bench.Workspace.Get<ObjectWindows>().Edit(instance, null));
            });
        }

        table.Ask("Edit object: static mesh with baked vertex colors", engine =>
        {
            var instance = bench.Open(engine, static settings => settings.AddStatic(3, WadMeshLightingType.VertexColors)).Place(new StaticInstance { WadObjectId = new WadStaticId(3) });

            return bench.Do(() => bench.Workspace.Get<ObjectWindows>().Edit(instance, null));
        });

        table.Ask("Edit object: portal", engine => bench.Open(engine).Do(() => bench.Workspace.Get<ObjectWindows>().Edit(bench.Handles.WallPortal, null)));

        AskAboutObjectNames(table, bench);
        AskAboutObjectProperties(table, bench);
        AskAboutObjectWindows(table, bench);
        AskAboutObjectColors(table, bench);
    }

    private static void AskAboutObjectNames(EngineTable table, EngineBench bench)
    {
        foreach ((string name, Func<ObjectInstance> create) in s_objects.Where(static item => item.Create() is PositionAndScriptBasedObjectInstance))
        {
            table.Ask($"script id or Lua name of a new object: {name}", engine =>
            {
                var instance = (PositionAndScriptBasedObjectInstance)create();

                Room hall = bench.Open(engine).Handles.Hall;
                bench.Workspace.Get<ObjectPlacement>().Place(instance, hall, new VectorInt2(6, 2));

                return Identity(instance);
            });

            table.Ask($"Rename object: {name}", engine =>
            {
                var instance = bench.Open(engine).Place((PositionBasedObjectInstance)create());

                return bench.Do(() => bench.Workspace.Get<ObjectInteractiveCommands>().Rename(instance, null));
            });

            table.Ask($"objects.rename: {name}", engine =>
            {
                var instance = bench.Open(engine).Place((PositionBasedObjectInstance)create());

                return bench.Command("objects.rename", new { target = bench.Target(instance), name = "a_name" });
            });

            table.Ask($"objects.assign-script-id: {name}", engine =>
            {
                var instance = bench.Open(engine).Place((PositionBasedObjectInstance)create());

                return bench.Command("objects.assign-script-id", new { target = bench.Target(instance) });
            });
        }

        table.Ask("objects.generate-lua-names", engine => bench.Open(engine).Command("objects.generate-lua-names"));
        table.Ask("script id or Lua name in a copied room: moveable", engine => Identity(CopyOfTheHall(bench.Open(engine)).Objects.OfType<MoveableInstance>().First()));
        table.Ask("script id or Lua name in a copied room: static mesh", engine => Identity(CopyOfTheHall(bench.Open(engine)).Objects.OfType<StaticInstance>().First()));
    }

    private static void AskAboutObjectProperties(EngineTable table, EngineBench bench)
    {
        void Edit(string question, Func<PositionBasedObjectInstance> create, Func<object, object> arguments)
            => table.Ask(question, engine =>
            {
                var instance = bench.Open(engine).Place(create());

                return bench.Command("objects.edit", arguments(bench.Target(instance)));
            });

        MoveableInstance Moveable() => new() { WadObjectId = new WadMoveableId(10) };
        StaticInstance Static() => new() { WadObjectId = new WadStaticId(3) };

        Edit("objects.edit OCB of a moveable", Moveable, static target => new { target, ocb = 7 });
        Edit("objects.edit OCB of a static mesh", Static, static target => new { target, ocb = 7 });
        Edit("objects.edit NG flags of a static mesh", Static, static target => new { target, ngFlags = new { burnLara = true } });
        Edit("objects.edit clear body of a moveable", Moveable, static target => new { target, clearBody = true });
        Edit("objects.edit scale of a static mesh", Static, static target => new { target, scale = 2.0 });
        Edit("objects.edit color of a moveable", Moveable, static target => new { target, color = new { r = 0.5, g = 0.25, b = 1.0 } });
        Edit("objects.edit color of a static mesh", Static, static target => new { target, color = new { r = 0.5, g = 0.25, b = 1.0 } });
        Edit("objects.edit sequence of a room sprite", static () => new SpriteInstance(), static target => new { target, spriteSequence = 0 });

        table.Ask("objects.edit mirror of a portal", engine =>
        {
            _ = bench.Open(engine);

            return bench.Command("objects.edit", new { target = bench.Target(bench.Handles.WallPortal), mirror = true });
        });

        foreach (string axis in new[] { "x", "roll" })
        {
            table.Ask($"objects.rotate a moveable around {axis}", engine =>
            {
                var instance = bench.Open(engine).Place(Moveable());

                return bench.Command("objects.rotate", new { target = bench.Target(instance), axis, degrees = 45 });
            });
        }

        table.Ask("objects.replace static meshes with an OCB", engine => bench.Open(engine, static settings => AddItems(settings)).Command("objects.replace", new { kind = "static", from = 3, to = 4, ocb = 4 }));
        table.Ask("objects.replace moveables with an OCB", engine => bench.Open(engine, static settings => AddItems(settings)).Command("objects.replace", new { kind = "moveable", from = 10, to = 11, ocb = 4 }));

        foreach ((string name, Func<PositionBasedObjectInstance> create) in new (string, Func<PositionBasedObjectInstance>)[] { ("moveable", Moveable), ("static mesh", Static) })
        {
            table.Ask($"objects.get-lua-properties: {name}", engine =>
            {
                var instance = bench.Open(engine).Place(create());

                return bench.Command("objects.get-lua-properties", new { target = bench.Target(instance) });
            });
        }

        foreach (string type in new[] { "boxVolume", "sphereVolume" })
        {
            table.Ask($"volumes.add {type}", engine =>
                bench.Open(engine).Command("volumes.add", new { room = 0, x = 6, z = 2, shape = type == "boxVolume" ? "box" : "sphere" }));
        }

        table.Ask("eventSets.add a volume event set", engine => bench.Open(engine).Command("eventSets.add", new { kind = "volume", name = "New set" }));
        table.Ask("eventSets.add a global event set", engine => bench.Open(engine).Command("eventSets.add", new { kind = "global", name = "New set" }));
    }

    private static void AskAboutObjectWindows(EngineTable table, EngineBench bench)
    {
        table.Ask("OCB: enabled in the moveable window", engine => MoveableWindow(bench.Open(engine)).IsOcbEnabled);
        table.Ask("label of the clear body flag in the moveable window", engine => MoveableWindow(bench.Open(engine)).ClearBodyLabel);

        foreach ((string name, uint slot) in new[] { ("moveable of slot 10", 10u), ("moveable of slot 341, the teeth spikes of TombEngine", 341u) })
        {
            table.Ask($"axes that the transform window can turn a {name} around", engine =>
                Axes(bench.Workspace.MakeWindow<TransformWindowViewModel>(bench.Open(engine).Place(new MoveableInstance { WadObjectId = new WadMoveableId(slot) }))));
        }

        foreach ((string name, Func<ObjectInstance> create) in s_objects.Where(static item => item.Name is "static mesh" or "imported geometry" or "sphere volume" or "flyby camera"))
        {
            table.Ask($"scale enabled in the transform window: {name}", engine =>
                bench.Workspace.MakeWindow<TransformWindowViewModel>(bench.Open(engine).Place((PositionBasedObjectInstance)create())).IsScaleEnabled);
        }

        table.Ask("replace window: a static mesh can be searched and replaced by its OCB", engine =>
        {
            _ = bench.Open(engine).Place(new StaticInstance { WadObjectId = new WadStaticId(3), Ocb = 6 });

            using var window = bench.Workspace.MakeTool<ReplaceObjectWindowViewModel>();

            window.ToggleItem((PositionBasedObjectInstance?)bench.Workspace.Selection.Object, ReplaceObjectWindowViewModel.ObjectSelectionType.Source);

            return new[] { window.IsSearchTypeEnabled, window.IsReplaceTypeEnabled };
        });

        table.Ask("replace window: the source text of a static mesh", engine =>
        {
            _ = bench.Open(engine).Place(new StaticInstance { WadObjectId = new WadStaticId(3), Ocb = 6 });

            using var window = bench.Workspace.MakeTool<ReplaceObjectWindowViewModel>();

            window.ToggleItem((PositionBasedObjectInstance?)bench.Workspace.Selection.Object, ReplaceObjectWindowViewModel.ObjectSelectionType.Source);

            return window.SourceText;
        });

        AskWhatShatters(table, bench);
    }

    private static void AskWhatShatters(EngineTable table, EngineBench bench)
    {
        // A slot that no catalog calls shatterable, and one that the catalogs of TR4 and TombEngine do.
        foreach (uint slot in new[] { 3u, 50u })
        {
            foreach (bool shatter in new[] { false, true })
            {
                string wad = shatter ? "on" : "off";

                table.Ask($"content browser: static mesh {slot} is shatterable, with the flag of the wad {wad}", engine =>
                {
                    _ = bench.Open(engine, settings => settings.AddStatic(slot, shatter: shatter));

                    var browser = bench.Workspace.MakePanel<ContentBrowserViewModel>();

                    browser.RefreshAssets(bench.LevelSettings);

                    return browser.AllItems.Single(static item => item.Category == AssetCategory.Statics).EffectiveCategories.Contains("Shatterable");
                });

                table.Ask($"placeables.list: static mesh {slot} is shatterable, with the flag of the wad {wad}",
                    engine => bench.Open(engine, settings => settings.AddStatic(slot, shatter: shatter)).Result("placeables.list", new { category = "shatterable" },
                        static result => result.GetProperty("total").GetInt32() > 0));
            }
        }
    }

    private static void AskAboutObjectColors(EngineTable table, EngineBench bench)
    {
        foreach ((string name, Func<ObjectInstance> create) in s_objects)
            table.Ask($"can be colored: {name}", engine => bench.Open(engine).Place((PositionBasedObjectInstance)create()).CanBeColored());

        foreach (WadMeshLightingType lighting in new[] { WadMeshLightingType.Normals, WadMeshLightingType.VertexColors })
        {
            table.Ask($"can be colored: moveable with a mesh lit by {lighting}",
                engine => bench.Open(engine, settings => settings.AddMoveable(10, lighting)).Place(new MoveableInstance { WadObjectId = new WadMoveableId(10) }).CanBeColored());
            table.Ask($"can be colored: static mesh lit by {lighting}",
                engine => bench.Open(engine, settings => settings.AddStatic(3, lighting)).Place(new StaticInstance { WadObjectId = new WadStaticId(3) }).CanBeColored());
        }

        // The small medipacks of TR1 and TR2, which are drawn as sprites there.
        foreach (uint slot in new[] { 108u, 171u })
        {
            table.Ask($"can be colored: moveable of the pickup slot {slot}",
                engine => bench.Open(engine, settings => settings.AddMoveable(slot)).Place(new MoveableInstance { WadObjectId = new WadMoveableId(slot) }).CanBeColored());
        }
    }

    private static MoveableWindowViewModel MoveableWindow(EngineBench bench)
        => bench.Workspace.MakeWindow<MoveableWindowViewModel>(bench.Place(new MoveableInstance { WadObjectId = new WadMoveableId(10) }));

    private static string Axes(TransformWindowViewModel window)
        => (window.IsRotationYEnabled ? "Y" : string.Empty) + (window.IsRotationXEnabled ? "X" : string.Empty) + (window.IsRotationZEnabled ? "Z" : string.Empty);

    private static string Identity(PositionAndScriptBasedObjectInstance instance)
        => (instance.ScriptId is not null, !string.IsNullOrEmpty(instance.LuaName)) switch
        {
            (true, true) => "id and name",
            (true, false) => "id",
            (false, true) => "name",
            _ => "nothing"
        };

    private static Room CopyOfTheHall(EngineBench bench)
    {
        var copy = bench.Workspace.Get<LevelClipboard>().CopyRooms(new System.Numerics.Vector2(40.0f, 40.0f));

        bench.Workspace.Get<LevelClipboard>().AddRooms(copy, new VectorInt2(40, 40));

        return bench.Level.ExistingRooms.Single(static room => room.Name.StartsWith("Hall", StringComparison.Ordinal) && room.Name.EndsWith("(Copy)", StringComparison.Ordinal));
    }

    private static void AddItems(LevelSettings settings)
    {
        settings.AddMoveable(10);
        settings.AddMoveable(11);
        settings.AddStatic(3);
        settings.AddStatic(4);
    }

    private static int? ItemOf(string kind)
        => kind switch
        {
            "moveable" => 10,
            "static" => 3,
            _ => null
        };
}
