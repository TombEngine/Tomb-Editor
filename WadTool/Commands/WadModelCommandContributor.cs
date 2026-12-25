#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;
using WadTool.Operations;
using WadTool.Sessions;

namespace WadTool.Commands;

/// <summary>Gives the command host the commands on whole models, by id and without a dialog.</summary>
/// <remarks>The rules of <see cref="WadContentCommandContributor"/> hold here too.</remarks>
/// <param name="workspace">The open wads, which tell whether a change still has to be saved.</param>
/// <param name="models">Writes the models.</param>
/// <param name="text">The texts of the titles, categories and descriptions.</param>
public sealed class WadModelCommandContributor(IWadWorkspace workspace, WadModelService models, ILocalizationService text) : ICommandContributor
{
    /// <inheritdoc />
    public string Contributor => "wadtool.models";

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
    {
        yield return WadAnswers.CreateCommand<ExportModelArguments, ExportModelResult>(text, workspace, WadToolCommandIds.ModelExport, CommandKind.Action, "ModelExport", "CategoryObject", Export);
    }

    private ExportModelResult Export(ExportModelArguments arguments)
    {
        var outcome = models.Export(
            WadAnswers.ParseArea(arguments.Area),
            WadAnswers.ToId(arguments.Id),
            arguments.Path,
            arguments.Animations,
            arguments.Fingerprint,
            arguments.Preset,
            arguments.Overwrite);

        return new ExportModelResult(outcome.Path, outcome.AnimationCount, outcome.Textures, outcome.SkippedNote is { } skipped ? [.. outcome.Notes, skipped] : outcome.Notes);
    }
}
