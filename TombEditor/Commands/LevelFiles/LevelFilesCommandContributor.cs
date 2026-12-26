#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Commands.LevelBuild;
using TombEditor.Commands.LevelInfo;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.LevelFiles;

/// <summary>
/// The Level files command group: the Actions <c>level.new</c>, <c>level.open</c>, <c>level.import</c> and <c>level.save</c> (<see cref="ILevelFileServices"/>), which reach the level file without a dialog and
/// answer the level after the command as <c>level.summary</c> gives it, and, under their interactive ids (Interactive wrappers), the interactive commands of the type <see cref="CommandType.File"/>
/// (<see cref="LevelFileInteractiveCommands"/>) but the three that build the level, which the Level build group claims. New, Open, Import, Save and Save as of the menu ask their questions, and after
/// their dialogs they run the same steps as these cores (<see cref="LevelFileServices"/>).
/// </summary>
/// <remarks>
/// None of the four is an undo step: a new, opened or imported level ends the undo history of the old one, and a save changes no level data.
/// </remarks>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="files">The cores.</param>
/// <param name="levelInfo">Reads the level back for the answers.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class LevelFilesCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ILevelFileServices files,
    ILevelInfoServices levelInfo,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.File).Excluding([.. LevelBuildCommandContributor.InteractiveCommandIds]), editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "level-files";

    /// <inheritdoc />
    protected override string CategoryKey => "LevelFiles.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<NewLevelArguments, LevelFileResult>(LevelFileCommandIds.New, "LevelFiles.New", New);
        yield return Core<OpenLevelArguments, LevelFileResult>(LevelFileCommandIds.Open, "LevelFiles.Open", Open);
        yield return Core<ImportLevelArguments, LevelFileResult>(LevelFileCommandIds.Import, "LevelFiles.Import", Import);
        yield return Core<SaveLevelArguments, LevelFileResult>(LevelFileCommandIds.Save, "LevelFiles.Save", Save);
    }

    private LevelFileResult New(NewLevelArguments arguments)
    {
        files.CreateNew(arguments.GameVersion, arguments.DiscardUnsavedChanges);

        return new LevelFileResult(levelInfo.Summary(), []);
    }

    private LevelFileResult Open(OpenLevelArguments arguments)
    {
        IReadOnlyList<string> warnings = files.Open(arguments.Path, arguments.DiscardUnsavedChanges);

        return new LevelFileResult(levelInfo.Summary(), warnings);
    }

    private LevelFileResult Import(ImportLevelArguments arguments)
    {
        IReadOnlyList<string> warnings = files.Import(arguments.Path, arguments.DiscardUnsavedChanges);

        return new LevelFileResult(levelInfo.Summary(), warnings);
    }

    private LevelFileResult Save(SaveLevelArguments arguments)
    {
        files.Save(arguments.Path, arguments.Overwrite, arguments.ReplaceChangedFile);

        return new LevelFileResult(levelInfo.Summary(), []);
    }
}
