using TestSupport;
using TombEditor.Features.DockableViews.RoomOptionsPanel;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    private static readonly string[] s_roomFlags = ["outside", "skybox", "noLensflare", "noPathfinding", "cold", "noCaustics", "damage"];

    private static readonly (string Name, string Command)[] s_roomFlagItems =
    [
        ("outside", "SetRoomOutside"), ("skybox", "SetRoomSkybox"), ("no lens flare", "SetRoomNoLensflare"), ("cold", "SetRoomCold"), ("no caustics", "SetRoomNoCaustics"), ("damage", "SetRoomDamage")
    ];

    private static void AskAboutRooms(EngineTable table, EngineBench bench)
    {
        table.Section("Rooms");

        AskTheRoomPanel(table, bench);
        AskTheRoomCommands(table, bench);
    }

    private static void AskTheRoomPanel(EngineTable table, EngineBench bench)
    {
        void Ask(string question, Func<RoomOptionsViewModel, object?> read, Action<LevelSettings>? change = null)
            => table.Ask(question, Of(bench, static bench => bench.Workspace.MakePanel<RoomOptionsViewModel>(), static panel => panel.Cleanup(), read, change));

        Ask("room types that the room panel offers", static panel => panel.RoomTypes);
        Ask("skybox: enabled in the room panel", static panel => panel.SupportsHorizon);
        Ask("outside: enabled in the room panel", static panel => panel.SupportsFlagOutside);
        Ask("cold: enabled in the room panel", static panel => panel.SupportsFlagCold);
        Ask("damage: enabled in the room panel", static panel => panel.SupportsFlagDamage);
        Ask("no lens flare: enabled in the room panel", static panel => panel.SupportsNoLensflare);
        Ask("no caustics: enabled in the room panel", static panel => panel.SupportsNoCaustics);
        Ask("light effect: enabled in the room panel", static panel => panel.SupportsLightEffect);
        Ask("strength of the light effect: enabled in the room panel", static panel => panel.SupportsLightEffectStrength);
        Ask("names of the light effects in the room panel", static panel => panel.Effects);
        Ask("portal shades that the room panel offers", static panel => panel.PortalShades);
        Ask("reverb: enabled in the room panel", static panel => panel.SupportsReverb);
        Ask("reverbs in the room panel", static panel => panel.ReverbValues.Count);
        Ask("names of the reverbs in the room panel", static panel => panel.ReverbValues);
        Ask("reverbs in the room panel, with the extra reverb presets on", static panel => panel.ReverbValues.Count, static settings => settings.GameEnableExtraReverbPresets = true);
        Ask("highest flip map group in the room panel", static panel => panel.FlipMaps[^1]);
        Ask("highest flip map group in the room panel, with alternate groups of TRX on", static panel => panel.FlipMaps[^1], static settings => settings.TrxUseAlternateGroups = true);

        table.Ask("what the room panel shows and says for a quicksand room", engine => ShowRoomType(bench.Open(engine), RoomType.Quicksand));
        table.Ask("what the room panel shows and says for a rain room", engine => ShowRoomType(bench.Open(engine), RoomType.Rain));
        table.Ask("what the room panel shows and says for a snow room", engine => ShowRoomType(bench.Open(engine), RoomType.Snow));
    }

    // The panel says so when the engine of the level has no such room, for example after a switch of the engine.
    private static EngineAnswer ShowRoomType(EngineBench bench, RoomType type)
    {
        bench.Handles.Hall.Properties.Type = type;

        var panel = bench.Workspace.MakePanel<RoomOptionsViewModel>();

        try
        {
            int shown = panel.SelectedRoomType;

            return new EngineAnswer(shown < 0 ? "nothing" : panel.RoomTypes[shown], bench.Said.Count == 0 ? null : string.Join("; ", bench.Said));
        }
        finally
        {
            panel.Cleanup();
        }
    }

    private static void AskTheRoomCommands(EngineTable table, EngineBench bench)
    {
        foreach (string flag in s_roomFlags)
            table.Ask($"rooms.set-flag {flag}", engine => bench.Open(engine).Command("rooms.set-flag", new { room = 0, flag, value = true }));

        foreach ((string name, string command) in s_roomFlagItems)
            table.Ask($"{name}: the menu item", engine => bench.Open(engine).Press(command));

        foreach (string type in new[] { "normal", "water", "quicksand", "rain", "snow" })
            table.Ask($"rooms.edit type {type}", engine => bench.Open(engine).Command("rooms.edit", new { room = 0, type }));

        table.Ask("rooms.edit strength 3 of a rain room", engine => bench.Open(engine).Command("rooms.edit", new { room = 0, type = "rain", typeStrength = 3 }));
        table.Ask("rooms.edit light effect", engine => bench.Open(engine).Command("rooms.edit", new { room = 0, effect = "glow", effectStrength = 1 }));
        table.Ask("rooms.edit portal shade", engine => bench.Open(engine).Command("rooms.edit", new { room = 0, lightInterpolation = "interpolate" }));

        foreach (int reverberation in new[] { 4, 5 })
            table.Ask($"rooms.edit reverb {reverberation}", engine => bench.Open(engine).Command("rooms.edit", new { room = 0, reverberation }));

        table.Ask("rooms.edit reverb 5, with the extra reverb presets on",
            engine => bench.Open(engine, static settings => settings.GameEnableExtraReverbPresets = true).Command("rooms.edit", new { room = 0, reverberation = 5 }));

        table.Ask("highest group that flipMaps.list tells", engine => bench.Open(engine).Result("flipMaps.list", new { }, static result => result.GetProperty("maxGroup").GetInt32()));
        table.Ask("highest group that flipMaps.list tells, with alternate groups of TRX on",
            engine => bench.Open(engine, static settings => settings.TrxUseAlternateGroups = true).Result("flipMaps.list", new { }, static result => result.GetProperty("maxGroup").GetInt32()));

        foreach (int group in new[] { 9, 10, 14, 15, 254, 255 })
            table.Ask($"flipMaps.set-group {group}", engine => bench.Open(engine).Command("flipMaps.set-group", new { room = 0, group }));

        foreach (int group in new[] { 9, 10 })
        {
            table.Ask($"flipMaps.set-group {group}, with alternate groups of TRX on",
                engine => bench.Open(engine, static settings => settings.TrxUseAlternateGroups = true).Command("flipMaps.set-group", new { room = 0, group }));
        }
    }
}
