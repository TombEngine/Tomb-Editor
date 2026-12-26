using System.Numerics;
using System.Reflection;
using TestSupport;
using TombEditor.Features.Dialogs.ImportedGeometryEditor;
using TombEditor.Features.DockableViews.ItemPropertiesPanel;
using TombEditor.Features.DockableViews.PalettePanel;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF.Views;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    private static void AskAboutTools(EngineTable table, EngineBench bench)
    {
        table.Section("Imported geometry, palette, gizmo and properties");

        ImportedGeometryInstance Geometry(TRVersion.Game engine)
            => bench.Open(engine).Place(new ImportedGeometryInstance { UseAlphaTestInsteadOfAlphaBlend = true });

        object? Window(TRVersion.Game engine, Func<ImportedGeometryWindowViewModel, object?> read)
        {
            using var window = bench.Workspace.MakeWindow<ImportedGeometryWindowViewModel>(Geometry(engine), bench.LevelSettings);

            return read(window);
        }

        table.Ask("imported geometry window: the alpha test is shown", engine => Window(engine, static window => window.HasAlphaTest));
        table.Ask("imported geometry window: the alpha test of an object that has it", engine => Window(engine, static window => window.UseAlphaTest));
        table.Ask("imported geometry window: the alpha test of an object that has it, after OK", engine =>
        {
            _ = Window(engine, static window =>
            {
                window.OkCommand.Execute(null);

                return null;
            });

            return ((ImportedGeometryInstance)bench.Workspace.Selection.Object!).UseAlphaTestInsteadOfAlphaBlend;
        });
        table.Ask("importedGeometry.edit alpha test", engine =>
        {
            ImportedGeometryInstance geometry = bench.Open(engine).Place(new ImportedGeometryInstance());

            return bench.Command("importedGeometry.edit", new { geometry = bench.Target(geometry), alphaTest = true });
        });

        AskAboutThePalette(table, bench);

        foreach ((string name, Func<PositionBasedObjectInstance> create) in new (string, Func<PositionBasedObjectInstance>)[]
        {
            ("moveable of slot 10", static () => new MoveableInstance { WadObjectId = new WadMoveableId(10) }), ("moveable of slot 341", static () => new MoveableInstance { WadObjectId = new WadMoveableId(341) }),
            ("static mesh", static () => new StaticInstance { WadObjectId = new WadStaticId(3) })
        })
        {
            table.Ask($"gizmo on a {name}: the axes that it turns around", engine => GizmoOn(bench.Open(engine), create(), static gizmo =>
                (gizmo.SupportRotationY ? "Y" : string.Empty) + (gizmo.SupportRotationX ? "X" : string.Empty) + (gizmo.SupportRotationZ ? "Z" : string.Empty)));
            table.Ask($"gizmo on a {name}: scales it", engine => GizmoOn(bench.Open(engine), create(), static gizmo => gizmo.SupportScale));
        }

        table.Ask("item properties panel: what it says about a moveable", engine =>
        {
            _ = bench.Open(engine).Place(new MoveableInstance { WadObjectId = new WadMoveableId(10) });

            var panel = new ItemPropertiesView();
            TestPanels.Of(bench.Workspace).Attach(panel);

            try
            {
                return ((LuaPropertyGridControl)panel.FindName("propertyGrid")).ViewModel?.StatusMessage;
            }
            finally
            {
                panel.Cleanup();
            }
        });
    }

    // The picker of the palette starts with the color of the selected object; a double of 0.5 is the normal brightness.
    private static void AskAboutThePalette(EngineTable table, EngineBench bench)
    {
        foreach ((string name, Func<PositionBasedObjectInstance> create) in new (string, Func<PositionBasedObjectInstance>)[]
        {
            ("moveable", static () => new MoveableInstance { WadObjectId = new WadMoveableId(10), Color = new Vector3(0.5f, 0.25f, 0.75f) }),
            ("static mesh", static () => new StaticInstance { WadObjectId = new WadStaticId(3), Color = new Vector3(0.5f, 0.25f, 0.75f) }),
            ("light", static () => new LightInstance(LightType.Point) { Color = new Vector3(0.5f, 0.25f, 0.75f) })
        })
        {
            table.Ask($"palette: the color that the picker starts with for a selected {name} of color 0.5 0.25 0.75", engine =>
            {
                _ = bench.Open(engine).Place(create());

                var palette = new PaletteGrid();
                TestPanels.Of(bench.Workspace).Attach(palette);

                palette.LoadPalette(bench.LevelSettings.Palette);
                Method(typeof(PaletteGrid), "PickColorFromDialog").Invoke(palette, [false]);

                return bench.PickerStart is { } color ? Color(color) : "no picker";
            });
        }
    }

    private static object? GizmoOn(EngineBench bench, PositionBasedObjectInstance instance, Func<TombLib.Graphics.BaseGizmo.PublicState, object?> read)
    {
        _ = bench.Place(instance);

        return read(bench.Workspace.MakePanel<Gizmo>(() => TombEditor.Controls.Panel3D.Panel3DSettings.Read(bench.Workspace.Settings)).GetPublicState());
    }

    // What a user reaches with the mouse only.
    private static MethodInfo Method(Type type, string name)
        => type.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingMethodException(type.Name, name);
}
