using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Features.Dialogs.LevelSettings;
using TombEditor.LevelResources;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    private static readonly DependencyProperty[] s_valueProperties =
        [ToggleButton.IsCheckedProperty, TextBox.TextProperty, Selector.SelectedItemProperty, Selector.SelectedValueProperty, Selector.SelectedIndexProperty];

    // One answer for controls that are shown together.
    private static object Same(params bool[] shown)
        => shown.Distinct().Count() == 1 ? shown[0] : string.Join(" ", shown);

    private static void AskAboutLevelSettings(EngineTable table, EngineBench bench)
    {
        table.Section("Level settings");

        void Window(string question, Func<LevelSettingsWindowViewModel, object?> read, Action<LevelSettings>? change = null)
            => table.Ask("level settings window: " + question, OfLevelSettingsWindow(bench, read, change));

        Window("the engines to choose from", static window => window.GameVersions);
        Window("the plugins and the 32-bit lighting of TRNG", static window => Same(window.HasScriptDirectory, window.HasSoundAreas, window.SupportsRoom32BitLighting));
        Window("the Lua script and the compression of textures", static window => Same(window.HasLuaScript, window.SupportsTextureCompression));
        Window("the packing of textures, the remap and the order of the rooms", static window => Same(window.SupportsAggressiveTexturePacking, window.SupportsAggressiveFloordataPacking,
            window.SupportsAnimatedTextureRemap, window.SupportsVerticalRoomOrder));
        Window("quick start, extra blending modes and extra reverbs", static window => Same(window.SupportsQuickStart, window.SupportsExtraBlendingModes, window.SupportsExtraReverbPresets));
        Window("the outfit of Lara and the weather of TR5", static window => Same(window.SupportsTr5LaraAndWeather, window.HasExtraSprites));
        Window("dithering of textures", static window => window.CanDither16BitTextures);
        Window("texture of the font", static window => window.HasFontTexture);
        Window("texture of the sky", static window => window.HasSkyTexture);
        Window("the page of TRX", static window => window.SupportsTrxOptions);
        Window("the samples come from MAIN.SFX", static window => window.UsesMainSfx);
        Window("the folders of the samples", static window => window.SupportsSamplePaths);
        Window("the text above the sound catalogs", static window => window.CatalogsPrompt);
        Window("the text above the samples", static window => window.SamplesPrompt);
        Window("the crawl height of Lara", static window => window.PlayerMovement.CanCrawl);
        Window("the file of the level after a change to the engine", static window => window.GameLevelFilePath);

        AskWhichStaticMeshesAreMerged(table, bench);
    }

    // The window itself: which of its controls a user can reach. The other questions ask the view model, and this one its bindings too.
    private static void AskWhatTheLevelSettingsWindowShows(EngineTable table, EngineBench bench)
    {
        table.Section("Level settings window: the controls that a user can reach");

        Dictionary<TRVersion.Game, Dictionary<string, bool>> usable = EngineTable.Engines.ToDictionary(static engine => engine, engine =>
            (Dictionary<string, bool>)OfLevelSettingsWindow(bench, static viewModel => UsableControls(new LevelSettingsWindow { DataContext = viewModel }))(engine)!);

        foreach (string control in usable.Values.SelectMany(static controls => controls.Keys).Distinct().Order(StringComparer.Ordinal))
            table.AskIfDifferent(control, engine => usable[engine].GetValueOrDefault(control));
    }

    private static Dictionary<string, bool> UsableControls(FrameworkElement root)
    {
        // The bindings of a window that is not shown get their values from the queue of the dispatcher.
        root.Dispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);

        var controls = new Dictionary<string, bool>(StringComparer.Ordinal);
        var open = new Stack<(DependencyObject Element, bool Shown)>([(root, true)]);

        while (open.TryPop(out (DependencyObject Element, bool Shown) next))
        {
            bool shown = next.Shown && next.Element is not UIElement { Visibility: not Visibility.Visible };

            foreach (DependencyProperty property in s_valueProperties)
            {
                if (next.Element is UIElement control && BindingOperations.GetBinding(control, property)?.Path?.Path is { Length: > 0 } path)
                    controls[path] = controls.GetValueOrDefault(path) || (shown && control.IsEnabled);
            }

            foreach (DependencyObject child in LogicalTreeHelper.GetChildren(next.Element).OfType<DependencyObject>())
                open.Push((child, shown));
        }

        return controls;
    }

    private static void AskWhichStaticMeshesAreMerged(EngineTable table, EngineBench bench)
    {
        foreach (bool shatter in new[] { false, true })
        {
            string wad = shatter ? "on" : "off";

            table.Ask($"level settings window: Select all but shatter merges static mesh 3, 50, with the flag of the wad {wad}", OfLevelSettingsWindow(bench, static window =>
            {
                window.SelectAllButShatterStaticsCommand.Execute(null);

                return window.StaticMeshMerges.OrderBy(static row => row.MeshId).Select(static row => row.Merge);
            }, settings =>
            {
                settings.AddStatic(3, shatter: shatter);
                settings.AddStatic(50, shatter: shatter);
            }));
        }
    }

    private static void AskAboutWads(EngineTable table, EngineBench bench)
    {
        table.Section("Wads of a level");

        string folder = Directory.CreateTempSubdirectory("EngineAnswers").FullName;

        try
        {
            foreach (TRVersion.Game version in TRVersion.NativeVersions)
            {
                string path = Path.Combine(folder, version + ".wad2");
                var wad = new Wad2 { GameVersion = version };

                Wad2Writer.SaveToFile(wad, path);

                foreach (TRVersion.Game newLevels in new[] { TRVersion.Game.TR4, TRVersion.Game.TRNG, TRVersion.Game.TRNGCE })
                {
                    // The default engine of the editor counts for a wad of TR4 only.
                    if (newLevels != TRVersion.Game.TR4 && version != TRVersion.Game.TR4)
                        continue;

                    string setting = $"with {newLevels} for new levels";

                    table.Ask($"a wad of {version} added by the user, {setting}: the engine afterwards", engine => bench.Open(engine).While(GeneralSettings.DefaultGameVersion, newLevels, () =>
                    {
                        _ = bench.Workspace.Get<LevelWadFiles>().MatchGameVersion(bench.LevelSettings, [wad]);

                        return bench.LevelSettings.GameVersion;
                    }));
                }

                table.Ask($"level settings window: the state of a wad of {version}",
                    OfLevelSettingsWindow(bench, static window => window.WadRows.Last().Message, settings => settings.Wads.Add(Loaded(wad))));
            }

            table.Ask("a wad of TR3 and one of TR4 added by the user",
                engine => bench.Open(engine).Do(() => bench.Workspace.Get<LevelWadFiles>().MatchGameVersion(bench.LevelSettings, [new Wad2 { GameVersion = TRVersion.Game.TR3 }, new Wad2 { GameVersion = TRVersion.Game.TR4 }])));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // A wad that was read without an error; the one of the kit has no path, which is an error of its own.
    private static ReferencedWad Loaded(Wad2 wad)
    {
        ReferencedWad loaded = InMemoryWad.Create(wad);

        loaded.LoadException = null;

        return loaded;
    }

    private static Func<TRVersion.Game, object?> OfLevelSettingsWindow(EngineBench bench, Func<LevelSettingsWindowViewModel, object?> read, Action<LevelSettings>? change = null)
        => Of(bench, static opened => opened.Workspace.MakeWindow<LevelSettingsWindowViewModel>(), static window => window.Dispose(), read, change);
}
