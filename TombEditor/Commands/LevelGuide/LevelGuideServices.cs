#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using TombEditor.Composition;
using TombEditor.Services;
using TombLib.AgentGuides;
using TombLib.AgentNotes;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelGuide;

/// <summary>
/// The core of the level guide group (see <see cref="ILevelGuideServices"/>). The service holds no state: it reads the game version and the movement setting of the level of the
/// editor when the core runs, the notes of the user from their files, and the text from <see cref="LevelToolbox.Embedded"/>, <see cref="LevelBuildingGuide.Embedded"/> and <see cref="EngineGuide"/>.
/// </summary>
/// <param name="editor">Gives the editor whose level the guide follows.</param>
public sealed class LevelGuideServices(EditorAccessor editor) : ILevelGuideServices
{
    // The guide reads only the level, so it takes the editor as the level it holds.
    private ILevelContext Context
        => editor.Current;

    /// <inheritdoc />
    public ToolboxAnswer ReadToolbox(ToolboxArguments arguments)
    {
        LevelSettings settings = Context.Level.Settings;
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
        LevelSettings settings = Context.Level.Settings;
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
    public EngineGuideAnswer ReadEngine(LevelGuideArguments arguments)
    {
        try
        {
            return EngineGuideAnswer.Of(Context.Level.Settings.GameVersion, arguments.Section);
        }
        catch (ArgumentException exception)
        {
            throw new CommandInvalidArgumentsException(exception.Message);
        }
    }

    /// <inheritdoc />
    public PlayTestGuideAnswer ReadPlay(LevelGuideArguments arguments)
    {
        GuideText guide = PlayTestGuide.Embedded;

        string text = arguments.Section is null
            ? guide.Whole
            : guide.FindSection(arguments.Section) ?? throw new CommandInvalidArgumentsException(guide.DescribeMissing(arguments.Section));

        return new PlayTestGuideAnswer(guide.Sections, arguments.Section, text);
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

    private static AgentNotesAnswer NotesOf(LevelSettings settings)
        => AgentNotesAnswer.OfLevel(settings.LevelFilePath, settings.MakeAbsolute(settings.GameDirectory));
}
