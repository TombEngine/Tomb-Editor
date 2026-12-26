#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.LevelStyle;

/// <summary>
/// The LevelStyle command group: the Query that measures the proportions of the level and holds them against the sample levels of a design guide (<see cref="ILevelStyleServices"/>). It sits in the Rules
/// category of the palette, beside the guides. The group claims no interactive command.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The query.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class LevelStyleCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ILevelStyleServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "level-style";

    /// <inheritdoc />
    protected override string CategoryKey => "LevelStyle.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<LevelStyleArguments, LevelStyleResult>(LevelStyleCommandIds.Measure, "LevelStyle.Measure", services.Measure);
    }
}
