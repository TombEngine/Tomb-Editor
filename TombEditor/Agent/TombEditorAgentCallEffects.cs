#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using TombEditor.Commands.LevelBuild;
using TombEditor.Commands.LevelSetup;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Workbench.AgentBridge;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Agent;

/// <summary>
/// Tells the user what a call of an agent would do with files outside the level (<see cref="AgentBridgeOptions.DescribeCall"/>): the program that <c>level.play</c> starts, the file that
/// <c>level.play</c> and <c>level.compile</c> write, and the change of either by <c>levelSettings.edit</c>.
/// </summary>
/// <remarks>
/// The game paths of the level settings decide which program the editor starts and which file it overwrites, so Auto asks about an edit that changes one of them, whatever it says about
/// the other edits of the settings.
/// </remarks>
/// <param name="sessions">Gives the open level, whose settings are read.</param>
/// <param name="text">The texts of the question.</param>
public sealed class TombEditorAgentCallEffects(ILevelSessionHost sessions, ILocalizationService text)
{
    // The names and the values bind as the commands bind their arguments; the other arguments of the edit are not read.
    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    /// <summary>
    /// Describes a call as it would run now. Call it on the UI thread, which owns the level.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <param name="arguments">The arguments of the call.</param>
    /// <returns>The description, or <see langword="null"/> for a command that touches no file outside the level that its arguments do not name.</returns>
    public AgentCallEffect? Describe(CommandDescriptor command, JsonElement? arguments)
    {
        // Without a level these commands change nothing.
        if (sessions.Current?.Level.Settings is not { } settings)
            return null;

        return command.Id switch
        {
            LevelBuildCommandIds.Play => DescribePlay(settings),
            LevelBuildCommandIds.Compile => new AgentCallEffect(DescribeLevelFile(settings)),
            LevelSetupCommandIds.Edit => DescribeEdit(settings, arguments),
            _ => null
        };
    }

    private AgentCallEffect DescribePlay(LevelSettings settings)
    {
        // The compile before the start moves the path to the folder layout of newer Tomb Engine versions, so the program is read as it will be then.
        LevelSettings started = settings.Clone();

        // Without a program the command refuses before it compiles.
        if (string.IsNullOrWhiteSpace(started.GameExecutableFilePath))
            return new AgentCallEffect(DescribeLevelFile(settings));

        started.ConvertLegacyTombEngineExecutablePath();

        return new AgentCallEffect(
            text.Format("~TombEditor.Agent.Effects.StartsProgram", Show(started, started.GameExecutableFilePath)) + Environment.NewLine + DescribeLevelFile(settings));
    }

    private string DescribeLevelFile(LevelSettings settings)
        => text.Format("~TombEditor.Agent.Effects.WritesLevelFile", Show(settings, settings.GameLevelFilePath));

    private AgentCallEffect DescribeEdit(LevelSettings settings, JsonElement? arguments)
    {
        GamePathArguments given;

        try
        {
            given = arguments is { ValueKind: JsonValueKind.Object } json ? json.Deserialize<GamePathArguments>(s_json) ?? new GamePathArguments() : new GamePathArguments();
        }
        catch (JsonException)
        {
            // The command refuses arguments that it cannot read. Should it read them after all, the user has seen them.
            return new AgentCallEffect(null, AsksInAuto: true);
        }

        LevelSettings edited = settings.Clone();

        if (given.Engine is { } engine && engine != settings.GameVersion && Enum.IsDefined(engine))
        {
            edited.GameVersion = engine;
            edited.ConvertLevelExtension();
        }

        edited.GameDirectory = given.GameDirectory ?? edited.GameDirectory;
        edited.GameLevelFilePath = given.GameLevelFilePath ?? edited.GameLevelFilePath;
        edited.GameExecutableFilePath = given.GameExecutableFilePath ?? edited.GameExecutableFilePath;

        List<string> changes = [];

        AddChange("~TombEditor.Agent.Effects.ChangesGameFolder", static settings => settings.GameDirectory);
        AddChange("~TombEditor.Agent.Effects.ChangesLevelFile", static settings => settings.GameLevelFilePath);
        AddChange("~TombEditor.Agent.Effects.ChangesProgram", static settings => settings.GameExecutableFilePath);

        return changes.Count == 0 ? new AgentCallEffect(null) : new AgentCallEffect(string.Join(Environment.NewLine, changes), AsksInAuto: true);

        // A path can change because it is stored differently, or because it starts with the game folder and that changes.
        void AddChange(string key, Func<LevelSettings, string?> pathOf)
        {
            string before = Show(settings, pathOf(settings));
            string after = Show(edited, pathOf(edited));

            if (before != after || pathOf(settings) != pathOf(edited))
                changes.Add(text.Format(key, before, after));
        }
    }

    // The full path, on one line whatever characters the settings hold, so a path cannot look like another line of the question.
    private static string Show(LevelSettings settings, string? path)
        => string.Concat((settings.MakeAbsolute(path) ?? string.Empty).Select(static character => char.IsControl(character) ? '?' : character));

    // The arguments of levelSettings.edit that decide the game paths; a new game version changes the extension of the level file.
    private sealed record GamePathArguments(
        TRVersion.Game? Engine = null,
        string? GameDirectory = null,
        string? GameLevelFilePath = null,
        string? GameExecutableFilePath = null);
}
