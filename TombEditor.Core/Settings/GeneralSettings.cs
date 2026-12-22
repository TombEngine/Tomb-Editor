using System;
using System.Collections.Generic;
using TombLib.LevelData;
using TombLib.Workbench.Settings;
using static TombEditor.Settings.SettingFactory;

namespace TombEditor.Settings;

/// <summary>
/// The settings of the page General: undo, the start of the program, autosave, the defaults of a new level and logging.
/// </summary>
public static class GeneralSettings
{
    private const string SystemGroup = "General/System";
    private const string Defaults = "General/Defaults";
    private const string Autosave = "General/Autosave";
    private const string Logging = "General/Logging";

    // The names of the levels of NLog, from the most to the least verbose.
    private static readonly string[] s_logLevels = ["Trace", "Debug", "Info", "Warn", "Error", "Fatal", "Off"];

    public static SettingDescriptor<int> UndoDepth { get; } = Whole(
        "editor.undoDepth", SystemGroup, 20, 1, 1000,
        "Undo / redo depth", "How many steps Undo can take back (1 to 1,000).");

    public static SettingDescriptor<bool> ReloadFilesAutomaticallyWhenChanged { get; } = Flag(
        "editor.reloadFilesAutomaticallyWhenChanged", SystemGroup, true,
        "Reload resources automatically when changed", "Loads the textures, wads, sound catalogs and imported geometry of the level again when their files change on disk.");

    public static SettingDescriptor<bool> OpenLastProjectOnStartup { get; } = Flag(
        "editor.openLastProjectOnStartup", SystemGroup, false,
        "Open last project on editor start-up", "Opens the level that was opened last when the editor starts without a file to open.");

    public static SettingDescriptor<bool> AllowMultipleInstances { get; } = Flag(
        "editor.allowMultipleInstances", SystemGroup, false,
        "Allow multiple instances", "Lets a second Tomb Editor start. Off, starting the editor again brings the running one to the front and opens the file there.");

    public static SettingDescriptor<TRVersion.Game> DefaultGameVersion { get; } = Choice(
        "newLevel.gameVersion", Defaults, TRVersion.Game.TRNG,
        "Default game version for new projects", "The game version of a new level.");

    public static SettingDescriptor<int> DefaultNewRoomSize { get; } = Whole(
        "newRoom.size", Defaults, 20, 3, 31,
        "Default new room size (with border walls)", "The width and the depth of a new room in sectors, border walls included (3 to 31).");

    public static SettingDescriptor<bool> GridNewRoom { get; } = Flag(
        "newRoom.gridBorderWalls", Defaults, false,
        "Grid border walls in new rooms", "Splits the border walls of the first room of a new level into squares, as the old room editor did.");

    public static SettingDescriptor<bool> UseHalfPixelCorrectionOnPrjImport { get; } = Flag(
        "prjImport.halfPixelCorrection", Defaults, false,
        "Use half-pixel UV correction on PRJ import", "Moves the texture coordinates of an imported PRJ level by half a pixel, as the old engines sampled them.");

    public static SettingDescriptor<bool> RespectFlybyPatchOnPrjImport { get; } = Flag(
        "prjImport.respectFlybyPatch", Defaults, true,
        "Respect T4Larson's mousepatch flyby handling on PRJ import", "Reads the flyby cameras of an imported PRJ level as the mouse patch of T4Larson wrote them.");

    public static SettingDescriptor<bool> EnableStepHeightControlsForUnsupportedEngines { get; } = Flag(
        "editor.stepHeightControlsForAllEngines", SystemGroup, false,
        "Enable step height controls for unsupported engines", "Offers the step height of the geometry tools for every engine, not only for TombEngine.");

    public static SettingDescriptor<int> StepHeight { get; } = Whole(
        "editor.stepHeight", SystemGroup, 256, 1, 1024,
        "Step height", "How far one step of the geometry tools raises or lowers, in world units: 32, 64, 128 or 256 (one click).");

    public static SettingDescriptor<bool> AutoSaveEnabled { get; } = Flag(
        "autoSave.enabled", Autosave, true,
        "Enable autosave", "Saves a copy of a changed level now and then, beside the level file.");

    public static SettingDescriptor<int> AutoSaveIntervalSeconds { get; } = Whole(
        "autoSave.intervalSeconds", Autosave, 500, 0, 10000,
        "Autosave interval, in seconds", "The time between two autosaves, in seconds; 0 never saves.", validMaximum: int.MaxValue);

    public static SettingDescriptor<string> AutoSaveDateTimeFormat { get; } = Text(
        "autoSave.dateTimeFormat", Autosave, "yyyy-MM-dd HH-mm",
        "Date-time format", "How the date and the time are written in the name of an autosave (a .NET format, such as yyyy-MM-dd HH-mm).");

    public static SettingDescriptor<bool> AutoSaveNamePutDateFirst { get; } = Flag(
        "autoSave.dateFirst", Autosave, true,
        "Put date first in autosave name", "Writes the date before the name of the level in the name of an autosave.");

    public static SettingDescriptor<string> AutoSaveNameSeparator { get; } = Text(
        "autoSave.nameSeparator", Autosave, " ",
        "Autosave name separator", "The text between the date and the name of the level in the name of an autosave.");

    public static SettingDescriptor<bool> AutoSaveCleanupEnabled { get; } = Flag(
        "autoSave.cleanUp", Autosave, true,
        "Clean up autosaves when amount is reached", "Deletes the oldest autosaves of a level when it has more than the count that is kept.");

    public static SettingDescriptor<int> AutoSaveCleanupMaxCount { get; } = Whole(
        "autoSave.keepCount", Autosave, 10, 0, 1_000_000,
        "Autosaves kept", "How many autosaves of a level are kept when the clean-up is on.", validMaximum: int.MaxValue);

    public static SettingDescriptor<string> LogMinimumLevel { get; } = new(
        "log.minimumLevel",
        Logging,
        "Debug",
        Title("log.minimumLevel", "Log level"),
        Description("log.minimumLevel", "The least important kind of message that the log keeps: Trace keeps everything, Off nothing. Applies at the next start."),
        SettingScopes.User,
        new SettingEditorHint.Choice(s_logLevels),
        static value => Array.Exists(s_logLevels, level => string.Equals(level, value, StringComparison.OrdinalIgnoreCase)) ? null : "The log level is Trace, Debug, Info, Warn, Error, Fatal or Off.");

    public static SettingDescriptor<bool> LogWriteToFile { get; } = Flag(
        "log.writeToFile", Logging, true,
        "Enable logging", "Writes the log to a file in the folder of the program. Applies at the next start.");

    public static SettingDescriptor<int> LogArchiveCount { get; } = Whole(
        "log.archiveCount", Logging, TombLib.Utils.Logging.DefaultArchiveCount, 0, 100,
        "Number of daily log files in history", "How many log files of earlier days are kept. Applies at the next start.", validMaximum: int.MaxValue);

    /// <summary>
    /// Gets every setting of the page, in its order.
    /// </summary>
    public static IReadOnlyList<SettingDescriptor> All { get; } =
    [
        AutoSaveEnabled, AutoSaveIntervalSeconds, AutoSaveDateTimeFormat, AutoSaveNamePutDateFirst, AutoSaveNameSeparator, AutoSaveCleanupEnabled, AutoSaveCleanupMaxCount,
        AllowMultipleInstances, OpenLastProjectOnStartup, ReloadFilesAutomaticallyWhenChanged, UndoDepth, EnableStepHeightControlsForUnsupportedEngines, StepHeight,
        DefaultGameVersion, DefaultNewRoomSize, GridNewRoom, RespectFlybyPatchOnPrjImport, UseHalfPixelCorrectionOnPrjImport,
        LogWriteToFile, LogArchiveCount, LogMinimumLevel
    ];
}
