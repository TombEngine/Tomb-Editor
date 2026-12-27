using TestSupport;
using TombEditor.Controls;
using TombEditor.Features.Dialogs.BumpMaps;
using TombEditor.Features.Dialogs.FootStepSounds;
using TombEditor.Features.DockableViews.TexturePanel;
using TombEditor.Tests.Infrastructure;
using TombEditor.Texturing;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.WPF.Features.AnimatedTextures;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    private static void AskAboutTextures(EngineTable table, EngineBench bench)
    {
        table.Section("Textures");

        object? Panel(TRVersion.Game engine, Func<TexturePanelViewModel, object?> read, Action<LevelSettings>? change = null)
        {
            var panel = bench.Workspace.MakePanel<TexturePanelViewModel>();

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
        }

        table.Ask("texture panel: the button of the footstep sounds is enabled", engine => Panel(engine, static panel => panel.IsTextureSoundsEnabled));
        table.Ask("texture panel: the button of the bump maps is enabled", engine => Panel(engine, static panel => panel.IsBumpMapsEnabled));
        table.Ask("texture panel: the materials are shown", engine => Panel(engine, static panel => panel.IsMaterialsVisible));
        table.Ask("window of the footstep sounds: the sounds", engine => bench.Open(engine).Workspace.MakeWindow<FootStepSoundsWindowViewModel>().SoundTypes);
        table.Ask("window of the bump maps: the levels", engine => bench.Open(engine).Workspace.MakeWindow<BumpMapsWindowViewModel>().Levels);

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
            using var context = bench.Open(engine).Workspace.MakeTool<TombEditorAnimatedTexturesContext>();
            var window = new AnimatedTexturesWindowViewModel(context, new WpfTextureMapView().Reading(bench.Workspace));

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
    }
}
