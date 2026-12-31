#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TombEditor.Commands;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Settings;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Describes the values of the commands of the editor that an extension can run with some (<see cref="InteractiveCommandValues"/>). A command is among them when it asks for nothing else; what
/// changes objects, rooms and sectors in other ways is an edit of the extension.
/// </summary>
/// <param name="sessions">Gives the open level, whose engine decides about the step heights.</param>
/// <param name="settings">Holds the step height of the user.</param>
/// <param name="selection">Has the arrow of the user, which says what corners a raise moves.</param>
/// <param name="modes">Knows the split that the user highlights.</param>
/// <param name="text">The texts, or <see langword="null"/> for the ones of the program.</param>
internal sealed class CommandValues(
    ILevelSessionHost sessions, ISettings settings, ICurrent<ISelectionService> selection, ICurrent<IModeService> modes, ILocalizationService? text = null)
{
    private const int MostClicks = 256;

    // The keys highlight as many, the floor or the ceiling itself among them.
    private const int MostSplits = 9;

    // As far as the heights of an edit go.
    private const int MostHeight = 1 << 20;

    private readonly ILocalizationService _text = text ?? new LocalizationService();

    /// <summary>
    /// Describes the values of each command.
    /// </summary>
    /// <returns>The values, by command.</returns>
    public IEnumerable<ProgramCommandValues> GetAll()
        => CommandHandler.Commands.Select(static command => command.Name).Where(InteractiveCommandValues.AreTakenBy)
            .Select(id => new ProgramCommandValues(id, () => GetOptions(id)) { Optional = ["height", "replace", "sounds"] });

    private IReadOnlyList<ExtensionOption> GetOptions(string id) => id switch
    {
        "NewLevel" => [GetEngine()],
        "OpenLevel" => [new FileOption("path", Text("Path"))],
        "SaveLevelAs" => [new FileOption("path", Text("Path"), FileOptionKind.FileToSave), GetReplace()],
        "ImportPrj" =>
        [
            new FileOption("path", Text("Path")),
            new FileOption("sounds", Text("Sounds")) { Description = Text("SoundsDescription") },
            new SwitchOption("respectMousepatch", Text("RespectMousepatch"), settings.Get(GeneralSettings.RespectFlybyPatchOnPrjImport)),
            new SwitchOption("halfPixelCorrection", Text("HalfPixelCorrection"), settings.Get(GeneralSettings.UseHalfPixelCorrectionOnPrjImport)),
            new SwitchOption("unattended", Text("Unattended")) { Description = Text("UnattendedImport") }
        ],
        "ExportRooms" => [new FileOption("path", Text("ModelPath"), FileOptionKind.FileToSave), GetReplace(), GetExportPreset()],
        "ImportRooms" => [new FileOption("path", Text("ModelPath"))],
        "SelectRoomsByTags" => [new TextOption("tags", Text("Tags")), new SwitchOption("allTags", Text("AllTags"))],
        "FlattenFloor" or "FlattenCeiling" => [new NumberOption("height", Text("Height"), Default: 0, Minimum: -MostHeight, Maximum: MostHeight) { Description = Text(id) }],
        "DetachFloorHalves" or "DetachCeilingHalves" => [GetCorners("corner", SectorCornerNames.SingleCorners)],
        "MergeRoomsHorizontally" => [new SwitchOption("overlap", Text("Overlap")), new SwitchOption("oversize", Text("Oversize"))],
        _ when InteractiveCommandValues.TurnsRooms(id) => [new SwitchOption("removePortals", Text("RemovePortals"))],
        _ when InteractiveCommandValues.TakesStep(id) => [GetStepHeight()],
        _ => [new NumberOption("clicks", Text("Clicks"), Default: 1, Minimum: 1, Maximum: MostClicks), GetStepHeight(), GetCorners("corners", SectorCornerNames.All), GetSplit(id)]
    };

    // The user sets the engine of a new level in the options of the editor.
    private ChoiceOption GetEngine()
    {
        OptionChoice[] choices = [.. EngineSpec.All.Select(static engine => new OptionChoice(EngineCatalog.GetName(engine.Version), engine.Name))];
        string usual = EngineCatalog.GetName(settings.Get(GeneralSettings.DefaultGameVersion));

        return new ChoiceOption("engine", Text("Engine"), choices.Any(choice => choice.Value == usual) ? usual : choices[0].Value, choices);
    }

    private SwitchOption GetReplace()
        => new("replace", Text("Replace")) { Description = Text("ReplaceDescription") };

    // The settings that the user used last, unless these are settings of their own.
    private ChoiceOption GetExportPreset()
    {
        string[] names = [.. IOSettingsPresets.GeometryExportSettingsPresets.Select(static preset => preset.Name)];
        string last = settings.Get(UiStateSettings.GeometryExportPreset);

        return new ChoiceOption("preset", Text("Preset"), names.Contains(last) ? last : names[0], [.. names.Select(static name => new OptionChoice(name, name))]);
    }

    // The arrow of the user decides when the extension does not. An arrow of an edge is no single corner.
    private ChoiceOption GetCorners(string name, IReadOnlyList<string> choices)
    {
        string current = sessions.Current is null ? choices[0] : SectorCornerNames.GetName(selection.Value.Sectors.Arrow);

        return new ChoiceOption(name, Text(name == "corner" ? "Corner" : "Corners"), choices.Contains(current) ? current : choices[0], [.. choices.Select(choice => new OptionChoice(choice, Text("Corner_" + choice)))]);
    }

    // The commands of the splits move the second one, as long as the user highlights none.
    private NumberOption GetSplit(string id)
    {
        int highlighted = sessions.Current is null ? 0 : modes.Value.HighlightedSplit;
        int usual = id.Contains("ED", StringComparison.Ordinal) || id.Contains("RF", StringComparison.Ordinal) ? 2 : 1;

        return new NumberOption("split", Text("Split"), highlighted == 0 ? usual : highlighted, Minimum: 1, Maximum: MostSplits);
    }

    // The heights that the editor offers for the engine, and the one of the user, which can be another one.
    private ChoiceOption GetStepHeight()
    {
        bool hasFineHeights = sessions.Current?.Level.Settings.Engine.Sectors.HasFineHeights == true || settings.Get(GeneralSettings.EnableStepHeightControlsForUnsupportedEngines);
        int current = hasFineHeights ? settings.Get(GeneralSettings.StepHeight) : Level.FullClickHeight;
        IEnumerable<int> heights = hasFineHeights ? [32, 64, 128, Level.FullClickHeight] : [Level.FullClickHeight];

        return new ChoiceOption(
            "step", Text("Step"), ToText(current), [.. heights.Append(current).Distinct().Order().Select(static height => new OptionChoice(ToText(height), ToText(height)))]);
    }

    private static string ToText(int number)
        => number.ToString(CultureInfo.InvariantCulture);

    private string Text(string key)
        => _text["~TombEditor.CommandValues." + key];
}
