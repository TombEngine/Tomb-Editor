using TestSupport;
using TombEditor.Controls;
using TombEditor.Features.Dialogs.BumpMaps;
using TombEditor.Features.Dialogs.FootStepSounds;
using TombEditor.Features.DockableViews.TexturePanel;
using TombEditor.Tests.Infrastructure;
using TombEditor.Texturing;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.WPF.Features.AnimatedTextures;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    private static readonly BlendMode[] s_blendModes =
    [
        BlendMode.Normal, BlendMode.AlphaTest, BlendMode.Additive, BlendMode.NoZTest, BlendMode.Subtract, BlendMode.Wireframe, BlendMode.Exclude, BlendMode.Screen, BlendMode.Lighten,
        BlendMode.AlphaBlend
    ];

    private static void AskAboutTextures(EngineTable table, EngineBench bench)
    {
        table.Section("Textures");

        object? Panel(TRVersion.Game engine, Func<TexturePanelViewModel, object?> read, Action<LevelSettings>? change = null)
        {
            var panel = bench.Editor.MakePanel<TexturePanelViewModel>();

            try
            {
                // The panel reads the engine when the level changes.
                _ = bench.Open(engine, change);
                panel.SelectedTexture = bench.LevelSettings.Textures[0];

                return read(panel);
            }
            finally
            {
                panel.Cleanup();
            }
        }

        foreach (bool extra in new[] { false, true })
        {
            string setting = extra ? "on" : "off";

            table.Ask($"texture panel: blend modes, with the extra modes {setting}", engine => Panel(engine, static panel => panel.BlendModeNames, settings => settings.GameEnableExtraBlendingModes = extra));

            foreach (BlendMode mode in s_blendModes)
            {
                table.Ask($"textures.apply blend mode {mode}, with the extra modes {setting}", engine => bench.Open(engine, settings => settings.GameEnableExtraBlendingModes = extra)
                    .Command("textures.apply", new { room = 0, faces = new { surfaces = new[] { "floor" } }, texture = new { texture = 0, area = FirstTile, blendMode = mode } }));
            }
        }

        table.Ask("texture panel: the button of the footstep sounds is enabled", engine => Panel(engine, static panel => panel.IsTextureSoundsEnabled));
        table.Ask("texture panel: the button of the bump maps is enabled", engine => Panel(engine, static panel => panel.IsBumpMapsEnabled));
        table.Ask("texture panel: the materials are shown", engine => Panel(engine, static panel => panel.IsMaterialsVisible));
        table.Ask("window of the footstep sounds: the sounds", engine => bench.Open(engine).Editor.MakeWindow<FootStepSoundsWindowViewModel>().SoundTypes);
        table.Ask("window of the bump maps: the levels", engine => bench.Open(engine).Editor.MakeWindow<BumpMapsWindowViewModel>().Levels);

        foreach (TextureFootStep.Type sound in new[] { TextureFootStep.Type.Stone, TextureFootStep.Type.Custom2, TextureFootStep.Type.Custom3, TextureFootStep.Type.Custom8 })
            table.Ask($"textures.set-footstep {sound}", engine => bench.Open(engine).Command("textures.set-footstep", new { area = new { texture = 0, area = FirstTile }, sound }));

        table.Ask("textures.set-bump", engine => bench.Open(engine).Command("textures.set-bump", new { area = new { texture = 0, area = FirstTile }, level = "level2" }));
        table.Ask("textures.get-tile-maps: tells the footstep sounds, the bump levels", engine => bench.Open(engine).Result("textures.get-tile-maps", new { texture = 0 },
            static result => new[] { "sounds", "bumpLevels" }.Select(name => result.GetProperty(name).ValueKind == System.Text.Json.JsonValueKind.Array)));

        foreach (float width in new[] { 256.0f, 300.0f, 1100.0f })
        {
            table.Ask(FormattableString.Invariant($"search for broken textures finds a face of {width} texels"), engine =>
            {
                var area = new TextureArea { Texture = bench.Open(engine).Handles.Texture, TexCoord0 = new(0.0f, 0.0f), TexCoord1 = new(width, 0.0f), TexCoord2 = new(width, 64.0f), TexCoord3 = new(0.0f, 64.0f) };

                bench.Handles.Island.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, area);

                return TextureSearch.Find([bench.Handles.Island], bench.LevelSettings, TextureSearchType.Broken, TextureArea.None, 1000, out _).Count > 0;
            });
        }

        AskAboutAnimatedTextures(table, bench);
    }

    private static void AskAboutAnimatedTextures(EngineTable table, EngineBench bench)
    {
        object? Window(TRVersion.Game engine, Func<AnimatedTexturesWindowViewModel, object?> read)
        {
            using var context = bench.Open(engine).Editor.MakeTool<TombEditorAnimatedTexturesContext>();
            var window = new AnimatedTexturesWindowViewModel(context, new WpfTextureMapView().Reading(bench.Editor));

            try
            {
                return read(window);
            }
            finally
            {
                window.OnWindowClosed();
            }
        }

        table.Ask("animated textures window: the types", engine => Window(engine, static window => window.AnimationTypes));
        table.Ask("animated textures window: the choice of the UV rotation of TRNG is shown", engine => Window(engine, static window => window.ShowNgUvRotateCombo));

        foreach (AnimatedTextureAnimationType type in Enum.GetValues<AnimatedTextureAnimationType>())
        {
            table.Ask($"animatedSets.add {type}", engine => bench.Open(engine).Command("animatedSets.add", new { frames = Frames, type }));
            table.Ask($"animatedSets.add {type} with 200 frames a second", engine => bench.Open(engine).Command("animatedSets.add", new { frames = Frames, type, fps = 200 }));
        }

        table.Ask("animatedSets.add uvRotate with a UV rotation of TRNG", engine => bench.Open(engine).Command("animatedSets.add", new { frames = Frames, type = "uvRotate", uvRotate = 4 }));
        table.Ask("animatedSets.add uvRotate with a direction and speed of TombEngine",
            engine => bench.Open(engine).Command("animatedSets.add", new { frames = Frames, type = "uvRotate", tenUvRotateDirection = 90, tenUvRotateSpeed = 0.5 }));
    }

    private static object FirstTile { get; } = new { x0 = 0, y0 = 0, x1 = 64, y1 = 64 };

    private static object[] Frames { get; } = [new { texture = 0, area = FirstTile, repeat = 1 }, new { texture = 0, area = new { x0 = 64, y0 = 0, x1 = 128, y1 = 64 }, repeat = 1 }];
}
