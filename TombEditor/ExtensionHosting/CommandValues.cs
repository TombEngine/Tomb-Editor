#nullable enable

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TombEditor.Commands;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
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
/// <param name="text">The texts, or <see langword="null"/> for the ones of the program.</param>
internal sealed class CommandValues(ILevelSessionHost sessions, ISettings settings, ILocalizationService? text = null)
{
    private const int MostClicks = 256;

    private readonly ILocalizationService _text = text ?? new LocalizationService();

    /// <summary>
    /// Describes the values of each command.
    /// </summary>
    /// <returns>The values, by command.</returns>
    public IEnumerable<ProgramCommandValues> GetAll()
        => CommandHandler.Commands.Select(static command => command.Name).Where(InteractiveCommandValues.AreTakenBy).Select(id => new ProgramCommandValues(id, () => GetOptions(id)));

    private IReadOnlyList<ExtensionOption> GetOptions(string id) => id switch
    {
        "OpenLevel" => [new FileOption("path", Text("Path"))],
        "SelectRoomsByTags" => [new TextOption("tags", Text("Tags")), new SwitchOption("allTags", Text("AllTags"))],
        _ when InteractiveCommandValues.TakesStep(id) => [GetStepHeight()],
        _ => [new NumberOption("clicks", Text("Clicks"), Default: 1, Minimum: 1, Maximum: MostClicks)]
    };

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
