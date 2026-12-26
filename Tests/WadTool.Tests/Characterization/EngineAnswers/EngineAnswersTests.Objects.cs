using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using System.Text.Json;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LuaProperties;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF.Services;
using WadTool.Commands;
using WadTool.Controls;
using WadTool.Features.Dialogs.LuaProperties;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Features.Dialogs.SkeletonEditor;
using WadTool.Features.Dialogs.StaticEditor;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Tests.Characterization.EngineAnswers;

public sealed partial class EngineAnswersTests
{
    // A static that shatters in some engines without a word of the user.
    private const uint ShatterSlot = 50;

    private static void AskAboutMeshes(EngineTable table, WadBench bench)
    {
        table.Section("Meshes and textures");

        table.Ask("mesh editor: the blend modes", engine => OfMeshEditor(bench, engine, null, static editor => editor.FaceAttributes.BlendModes));

        foreach (BlendMode mode in Enum.GetValues<BlendMode>())
            table.Ask($"mesh.setFaces with the blend mode {mode}", engine => bench.Open(engine).Command(WadToolCommandIds.MeshSetFaces, new SetFacesArguments(s_static, All: true, BlendMode: mode)));

        table.Ask("mesh editor of an object: shows the materials and the animated textures",
            engine => OfMeshEditor(bench, engine, new WadMoveableId(WadFixture.RichMoveableId), static editor => editor.TextureList.ShowTextureTools));

        table.Ask("mesh editor of the wad: shows the materials and the animated textures", engine => OfMeshEditor(bench, engine, null, static editor => editor.TextureList.ShowTextureTools));

        foreach (int vertices in new[] { 100, 300 })
        {
            table.Ask($"mesh editor: the highest vertex of a mesh of {vertices} that a skin joint connects to", engine =>
            {
                using var panel = new PanelRenderingMesh();

                SetField(panel, "_gameVersion", engine);
                panel.Mesh = new WadMesh { VertexPositions = [.. Enumerable.Repeat(Vector3.Zero, vertices)] };

                return panel.SafeVertexRemapLimit == int.MaxValue ? "no limit" : panel.SafeVertexRemapLimit;
            });
        }

        table.Ask("convert to UV-mapped: the size of the texture page of a face with a texture of 1024 pixels", engine =>
        {
            var item = new WadStatic(new WadStaticId(5)) { Mesh = WadFixture.Mesh("Large", 4, WadFixture.GradientTexture(1024, 1024), 1, WadMeshLightingType.Normals) };
            var wad = new Wad2 { GameVersion = engine };

            wad.Add(item.Id, item);
            _ = WadObjectOperations.ConvertUvMapping(wad, [item.Id], true);

            Rectangle2 area = wad.Statics[item.Id].Mesh.Polys[0].Texture.ParentArea;

            return $"{area.Width} x {area.Height}";
        });

        foreach (AnimatedTextureAnimationType type in Enum.GetValues<AnimatedTextureAnimationType>())
        {
            table.Ask($"animatedSets.add {type}", engine => bench.Open(engine).Command(WadToolCommandIds.AnimatedSetsAdd,
                new AddAnimatedSetArguments([new AnimatedFrameValue(new PixelRectangle(0, 0, 8, 8), s_static, 0), new AnimatedFrameValue(new PixelRectangle(8, 8, 8, 8), s_static, 0)], Type: type)));
        }
    }

    private static void AskAboutObjects(EngineTable table, WadBench bench)
    {
        table.Section("Skeletons, statics and Lua properties");

        table.Ask("skeleton editor: shows the skin mesh", engine => OfSkeleton(bench, engine, null, WadFixture.RichMoveableId, static (editor, _) => editor.SkinVisible));

        table.Ask("skeleton editor: the slot whose meshes stand for the empty meshes of Lara", engine => OfSkeleton(bench, engine, FillWithSkins, 0,
            static (_, panel) => panel.Skeleton[0].DisplayMesh.Name));

        table.Ask("static editor: the shatter option can be changed", engine => OfStaticEditor(bench, engine, static editor => editor.ShatterControlsEnabled));
        table.Ask("static editor: the sound of the shatter can be chosen", engine => OfStaticEditor(bench, engine, static editor => editor.SoundEnabled));

        table.Ask($"static editor: the static {ShatterSlot} shatters after a reset", engine => OfStaticEditor(bench, engine, static editor =>
        {
            editor.ResetShatterAttributesCommand.Execute(null);

            return editor.WorkingStatic.Shatter;
        }));

        table.Ask("static.setProperties: shatter", engine => bench.Open(engine).Command(WadToolCommandIds.StaticSetProperties, new SetStaticPropertiesArguments(s_static, Shatter: true)));

        table.Ask("Lua properties window: the number of moveables that have properties", engine => MoveablesWithProperties(bench, engine).Count);

        table.Ask("Lua properties window: the first moveable that has properties, and how many", engine =>
        {
            List<(uint Slot, int Count)> found = MoveablesWithProperties(bench, engine);

            return found.Count == 0 ? "none" : $"{found[0].Slot} with {found[0].Count}";
        });

        table.Ask("Lua properties window: says that a moveable without properties has none", engine =>
        {
            LuaPropertiesWindowViewModel window = OpenProperties(bench, engine, static _ => { });

            window.SelectedObject = window.Objects.First(static entry => entry.Id.Equals(new WadStaticId(5)));

            return !string.IsNullOrEmpty(window.PropertyGrid.StatusMessage);
        });

        table.Ask("object.setLuaProperties: a property that the catalog of TombEngine has", engine =>
        {
            uint slot = MoveablesWithProperties(bench, TRVersion.Game.TombEngine)[0].Slot;
            var id = new WadMoveableId(slot);
            string name = LuaPropertyCatalog.GetDefinitions(ObjectKind.Moveable, slot, TRVersion.Game.TombEngine)[0].InternalName;

            return bench.Open(engine, wad => wad.Moveables[id] = new WadMoveable(id))
                .Command(WadToolCommandIds.ObjectSetLuaProperties, new SetLuaPropertiesArguments(new WadObjectIdArgument(WadObjectIdArgument.Moveable, slot), [new LuaPropertyValue(name, null)]));
        });
    }

    private static List<(uint Slot, int Count)> MoveablesWithProperties(WadBench bench, TRVersion.Game engine)
    {
        LuaPropertiesWindowViewModel window = OpenProperties(bench, engine, static wad =>
        {
            for (uint slot = 0; slot < SlotCount; slot++)
                wad.Moveables[new WadMoveableId(slot)] = new WadMoveable(new WadMoveableId(slot));
        });

        var found = new List<(uint, int)>();

        foreach (var entry in window.Objects)
        {
            window.SelectedObject = entry;

            if (entry.Id is WadMoveableId moveable && window.PropertyGrid.Properties.Count > 0)
                found.Add((moveable.TypeId, window.PropertyGrid.Properties.Count));
        }

        return found;
    }

    private static LuaPropertiesWindowViewModel OpenProperties(WadBench bench, TRVersion.Game engine, Action<Wad2> change)
        => new(bench.Open(engine, change).Host.Workspace.Destination!, null, new LocalizationService());

    // The meshes are named after their slot. A mesh that Lara has twice stands for the one of her skin.
    private static void FillWithSkins(Wad2 wad)
    {
        for (uint slot = 0; slot < SlotCount; slot++)
        {
            var moveable = new WadMoveable(new WadMoveableId(slot));

            for (int bone = 0; bone < 2; bone++)
                moveable.Bones.Add(new WadBone { Mesh = new WadMesh { Name = slot.ToString() } });

            wad.Moveables[moveable.Id] = moveable;
        }
    }

    private static object? OfMeshEditor(WadBench bench, TRVersion.Game engine, IWadObjectId? focus, Func<MeshEditorWindowViewModel, object?> read)
    {
        WadToolTestHost host = bench.Open(engine).Host;

        using EditorSession session = host.OpenEditor(new WadMoveableId(WadFixture.RichMoveableId));

        return read(new MeshEditorWindowViewModel(session, host.Provider.GetRequiredService<IMessenger>(), host.Session.Configuration, focusObjectId: focus));
    }

    private static object? OfSkeleton(WadBench bench, TRVersion.Game engine, Action<Wad2>? change, uint slot, Func<SkeletonEditorWindowViewModel, PanelRenderingSkeleton, object?> read)
    {
        WadToolTestHost host = bench.Open(engine, change).Host;

        using var panel = new PanelRenderingSkeleton();
        using EditorSession session = host.OpenEditor(new WadMoveableId(slot));

        var editor = new SkeletonEditorWindowViewModel(session, host.Session.Configuration, host.Editors);

        editor.AttachPanel(panel);

        try
        {
            return read(editor, panel);
        }
        finally
        {
            editor.Detach();
        }
    }

    private static object? OfStaticEditor(WadBench bench, TRVersion.Game engine, Func<StaticEditorWindowViewModel, object?> read)
    {
        var id = new WadStaticId(ShatterSlot);
        WadToolTestHost host = bench.Open(engine, wad => wad.Add(id, wad.Statics[new WadStaticId(5)].Clone())).Host;

        using var panel = new PanelRenderingStaticEditor();
        using EditorSession session = host.OpenEditor(id);

        var editor = new StaticEditorWindowViewModel(session, host.Session.Configuration, host.Provider.GetRequiredService<IReferenceLevelService>(), host.Editors, bench.Wad.Statics[id]);

        editor.AttachPanel(panel);
        editor.Shatter = true;

        return read(editor);
    }
}
