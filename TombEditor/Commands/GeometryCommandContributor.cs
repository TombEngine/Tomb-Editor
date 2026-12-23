#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands;

/// <summary>
/// The Geometry command group: the interactive commands of the type <see cref="CommandType.Geometry"/> under their interactive ids (Interactive wrappers), and the Action cores
/// <c>geometry.*</c> that change the heights, the splits and the portals of the sectors of a room by explicit arguments (<see cref="ISectorServices"/>).
/// </summary>
public sealed class GeometryCommandContributor : CommandGroupContributor
{
    private readonly ISectorServices _services;

    /// <summary>
    /// Initializes a new instance of the <see cref="GeometryCommandContributor"/> class.
    /// </summary>
    /// <param name="editor">Gives the editor that the interactive commands run on.</param>
    /// <param name="states">Tells which commands are toggles and whether they are on.</param>
    /// <param name="services">The cores of the sector commands.</param>
    /// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
    /// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
    public GeometryCommandContributor(EditorAccessor editor, InteractiveCommandStates states, ISectorServices services, ILocalizationService? text = null, Func<IWindowOwner?>? getWindowOwner = null)
        : base(CommandGroupClaim.OfTypes(CommandType.Geometry), editor, states, text, getWindowOwner)
        => _services = services;

    /// <inheritdoc />
    public override string Contributor => "geometry";

    /// <inheritdoc />
    protected override string CategoryKey => "Geometry.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<RaiseArguments, SectorEditResult>(SectorCommandIds.Raise, "Geometry.Raise", _services.Raise);
        yield return Core<RandomizeArguments, SectorEditResult>(SectorCommandIds.Randomize, "Geometry.Randomize", _services.Randomize);
        yield return Core<SurfaceStepArguments, SectorEditResult>(SectorCommandIds.Realign, "Geometry.Realign", _services.Realign);
        yield return Core<SurfaceStepArguments, SectorEditResult>(SectorCommandIds.ConvertToQuads, "Geometry.ConvertToQuads", _services.ConvertToQuads);
        yield return Core<SurfaceStepArguments, SectorEditResult>(SectorCommandIds.Smooth, "Geometry.Smooth", _services.Smooth);
        yield return Core<SurfaceStepArguments, SectorEditResult>(SectorCommandIds.Average, "Geometry.Average", _services.Average);
        yield return Core<FlipSplitArguments, SectorEditResult>(SectorCommandIds.FlipSplit, "Geometry.FlipSplit", _services.FlipSplit);
        yield return Core<GridWallsArguments, SectorEditResult>(SectorCommandIds.GridWalls, "Geometry.GridWalls", _services.GridWalls);
        yield return Core<FlattenArguments, SectorEditResult>(SectorCommandIds.Flatten, "Geometry.Flatten", _services.Flatten);
        yield return Core<ResetGeometryArguments, SectorEditResult>(SectorCommandIds.Reset, "Geometry.Reset", _services.Reset);
        yield return Core<DetachHalvesArguments, SectorEditResult>(SectorCommandIds.DetachHalves, "Geometry.DetachHalves", _services.DetachHalves);
        yield return Core<JoinHalvesArguments, SectorEditResult>(SectorCommandIds.JoinHalves, "Geometry.JoinHalves", _services.JoinHalves);
        yield return Core<AddPortalArguments, SectorEditResult>(SectorCommandIds.AddPortal, "Geometry.AddPortal", _services.AddPortal);
    }
}
