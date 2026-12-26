#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using TombEditor.Sessions;
using TombLib.AgentGuides;
using TombLib.AgentNotes;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelGuide;

/// <summary>
/// The core of the level guide group (see <see cref="ILevelGuideServices"/>). The service belongs to one level session: it reads the game version and the movement setting of its
/// level when the core runs, the notes of the user from their files, and the text from <see cref="LevelToolbox.Embedded"/>, <see cref="LevelBuildingGuide.Embedded"/> and <see cref="EngineGuide"/>.
/// </summary>
/// <param name="session">The level session whose level the guide follows.</param>
public sealed class LevelGuideServices(LevelSession session) : ILevelGuideServices
{
    /// <inheritdoc />
    public ToolboxAnswer ReadToolbox(ToolboxArguments arguments)
    {
        LevelSettings settings = session.Level.Settings;
        GuideText toolbox = LevelToolbox.Embedded.Of(settings.GameVersion);

        string text = arguments.Section is null
            ? toolbox.Whole
            : toolbox.FindSection(arguments.Section) ?? throw new CommandInvalidArgumentsException(toolbox.DescribeMissing(arguments.Section));

        var answer = new ToolboxAnswer(settings.GameVersion, toolbox.Sections, arguments.Section, text, NotesOf(settings), string.Empty);

        return answer with { Fingerprint = QueryFingerprint.Of(answer) };
    }

    /// <inheritdoc />
    public LevelGuideAnswer Read(LevelGuideArguments arguments)
    {
        LevelSettings settings = session.Level.Settings;
        MovementProfile profile = MovementProfile.Of(settings);
        LevelBuildingGuide guide = LevelBuildingGuide.Embedded;

        string text;

        if (arguments.Section is null)
        {
            text = guide.Render(profile);
        }
        else
        {
            text = guide.RenderSection(arguments.Section, profile)
                ?? throw new CommandInvalidArgumentsException(guide.DescribeMissing(arguments.Section));
        }

        var answer = new LevelGuideAnswer(settings.GameVersion, MovementProfile.IsDefaultOf(settings), guide.Sections, arguments.Section, text, NotesOf(settings), string.Empty);

        return answer with { Fingerprint = QueryFingerprint.Of(answer) };
    }

    /// <inheritdoc />
    public EngineGuideAnswer ReadEngine(EngineGuideArguments arguments)
    {
        try
        {
            return EngineGuideAnswer.Of(session.Level.Settings.GameVersion, arguments.Section, arguments.Engine, arguments.Scripting);
        }
        catch (ArgumentException exception)
        {
            throw new CommandInvalidArgumentsException(exception.Message);
        }
    }

    /// <inheritdoc />
    public TriggerGuideAnswer ReadTriggers(LevelGuideArguments arguments)
    {
        TRVersion.Game game = session.Level.Settings.GameVersion;
        GuideText guide = TriggerGuide.Embedded.Of(game);

        return new TriggerGuideAnswer(game, guide.Sections, arguments.Section, TextOf(guide, arguments.Section));
    }

    /// <inheritdoc />
    public PlayTestGuideAnswer ReadPlay(LevelGuideArguments arguments)
    {
        GuideText guide = PlayTestGuide.Embedded;

        return new PlayTestGuideAnswer(guide.Sections, arguments.Section, TextOf(guide, arguments.Section));
    }

    /// <inheritdoc />
    public DesignGuideAnswer ReadDesign(DesignGuideArguments arguments)
    {
        if (arguments.Guide is not { } id)
        {
            return arguments is { Section: null, Reference: false }
                ? new DesignGuideAnswer(DesignGuides.List, null, false, [], null, null)
                : throw new CommandInvalidArgumentsException("A section and a reference belong to a guide: give guide too.");
        }

        GuideText guide = DesignGuides.Find(id)
            ?? throw new CommandInvalidArgumentsException(DesignGuides.DescribeMissing(id));

        if (arguments.Reference)
            guide = DesignGuides.FindReference(id) ?? throw new CommandInvalidArgumentsException($"The design guide {id} has no reference.");

        string text = arguments.Section is null
            ? guide.Whole
            : guide.FindSection(arguments.Section) ?? throw new CommandInvalidArgumentsException(guide.DescribeMissing(arguments.Section));

        return new DesignGuideAnswer(DesignGuides.List, id, arguments.Reference, guide.Sections, arguments.Section, text);
    }

    // A guide as it is written, or one section of it.
    private static string TextOf(GuideText guide, string? section)
        => section is null ? guide.Whole : guide.FindSection(section) ?? throw new CommandInvalidArgumentsException(guide.DescribeMissing(section));

    private static AgentNotesAnswer NotesOf(LevelSettings settings)
        => AgentNotesAnswer.OfLevel(settings.LevelFilePath, settings.MakeAbsolute(settings.GameDirectory));
}
