#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands;

/// <summary>
/// The Geometry command group: the 66 legacy commands of the type <see cref="CommandType.Geometry"/> under their legacy ids (Interactive wrappers), and the Action cores
/// <c>geometry.*</c> that change the heights, the splits and the portals of the sectors of a room by explicit arguments (<see cref="ISectorServices"/>).
/// </summary>
public sealed class GeometryCommandContributor : CommandGroupContributor
{
    private readonly ISectorServices _services;

    /// <summary>
    /// Initializes a new instance of the <see cref="GeometryCommandContributor"/> class.
    /// </summary>
    /// <param name="editor">Gives the editor that the legacy commands run on.</param>
    /// <param name="states">Tells which commands are toggles and whether they are on.</param>
    /// <param name="services">The cores of the sector commands.</param>
    /// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
    /// <param name="getWindowOwner">Returns the window that owns the dialogs of a legacy command, or <see langword="null"/> for the window of the moment.</param>
    public GeometryCommandContributor(EditorAccessor editor, LegacyCommandStates states, ISectorServices services, ILocalizationService? text = null, Func<IWindowOwner?>? getWindowOwner = null)
        : base(CommandType.Geometry, editor, states, text, getWindowOwner)
        => _services = services;

    /// <inheritdoc />
    public override string Contributor => "geometry";

    /// <inheritdoc />
    protected override string CategoryKey => "CategoryGeometry";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<RaiseArguments, SectorEditResult>(SectorCommandIds.Raise, "GeometryRaise", _services.Raise);
        yield return Core<RandomizeArguments, SectorEditResult>(SectorCommandIds.Randomize, "GeometryRandomize", _services.Randomize);
        yield return Core<SurfaceStepArguments, SectorEditResult>(SectorCommandIds.Realign, "GeometryRealign", _services.Realign);
        yield return Core<SurfaceStepArguments, SectorEditResult>(SectorCommandIds.ConvertToQuads, "GeometryConvertToQuads", _services.ConvertToQuads);
        yield return Core<SurfaceStepArguments, SectorEditResult>(SectorCommandIds.Smooth, "GeometrySmooth", _services.Smooth);
        yield return Core<SurfaceStepArguments, SectorEditResult>(SectorCommandIds.Average, "GeometryAverage", _services.Average);
        yield return Core<FlipSplitArguments, SectorEditResult>(SectorCommandIds.FlipSplit, "GeometryFlipSplit", _services.FlipSplit);
        yield return Core<GridWallsArguments, SectorEditResult>(SectorCommandIds.GridWalls, "GeometryGridWalls", _services.GridWalls);
        yield return Core<FlattenArguments, SectorEditResult>(SectorCommandIds.Flatten, "GeometryFlatten", _services.Flatten);
        yield return Core<ResetGeometryArguments, SectorEditResult>(SectorCommandIds.Reset, "GeometryReset", _services.Reset);
        yield return Core<AddPortalArguments, SectorEditResult>(SectorCommandIds.AddPortal, "GeometryAddPortal", _services.AddPortal);
    }
}
