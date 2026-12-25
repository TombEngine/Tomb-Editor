#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;
using WadTool.Operations;
using WadTool.Sessions;

namespace WadTool.Commands;

/// <summary>Gives the command host the commands on whole models, by id and without a dialog.</summary>
/// <remarks>The rules of <see cref="WadContentCommandContributor"/> hold here too.</remarks>
/// <param name="workspace">The open wads, which tell whether a change still has to be saved.</param>
/// <param name="models">Writes and resizes the models.</param>
/// <param name="text">The texts of the titles, categories and descriptions.</param>
public sealed class WadModelCommandContributor(IWadWorkspace workspace, WadModelService models, ILocalizationService text) : ICommandContributor
{
    /// <inheritdoc />
    public string Contributor => "wadtool.models";

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
    {
        yield return WadAnswers.CreateCommand<ExportModelArguments, ExportModelResult>(text, workspace, WadToolCommandIds.ModelExport, CommandKind.Action, "ModelExport", "CategoryObject", Export);
        yield return WadAnswers.CreateCommand<ResizeModelArguments, ResizeModelResult>(text, workspace, WadToolCommandIds.ModelResize, CommandKind.Action, "ModelResize", "CategoryObject", Resize);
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

    private ResizeModelResult Resize(ResizeModelArguments arguments)
    {
        bool hasAxis = arguments.X is not null || arguments.Y is not null || arguments.Z is not null;

        if (hasAxis == arguments.Factor is not null)
            throw new ArgumentException("Give either factor, for all axes, or at least one of x, y and z.");

        var factors = arguments.Factor is { } factor ? new Vector3(factor) : new Vector3(arguments.X ?? 1.0f, arguments.Y ?? 1.0f, arguments.Z ?? 1.0f);
        var (changed, size, notes, scale) = models.Resize(WadAnswers.ToId(arguments.Id), factors, arguments.Movement, arguments.OfOriginal);

        return new ResizeModelResult(changed, size.X, size.Y, size.Z, notes, ScaleValue.From(scale));
    }
}
