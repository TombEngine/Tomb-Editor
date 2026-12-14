#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands;

/// <summary>
/// The Sectors command group: the 17 legacy commands of the type <see cref="CommandType.Sectors"/> under their legacy ids (Interactive wrappers), and the Action cores <c>sectors.*</c> that set the
/// type, the flags and the diagonal steps of the sectors of a room by explicit arguments (<see cref="ISectorServices"/>).
/// </summary>
public sealed class SectorsCommandContributor : CommandGroupContributor
{
    private readonly ISectorServices _services;

    /// <summary>
    /// Initializes a new instance of the <see cref="SectorsCommandContributor"/> class.
    /// </summary>
    /// <param name="editor">Gives the editor that the legacy commands run on.</param>
    /// <param name="states">Tells which commands are toggles and whether they are on.</param>
    /// <param name="services">The cores of the sector commands.</param>
    /// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
    /// <param name="getWindowOwner">Returns the window that owns the dialogs of a legacy command, or <see langword="null"/> for the window of the moment.</param>
    public SectorsCommandContributor(EditorAccessor editor, LegacyCommandStates states, ISectorServices services, ILocalizationService? text = null, Func<IWindowOwner?>? getWindowOwner = null)
        : base(CommandType.Sectors, editor, states, text, getWindowOwner)
        => _services = services;

    /// <inheritdoc />
    public override string Contributor => "sectors";

    /// <inheritdoc />
    protected override string CategoryKey => "CategorySectors";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<SetSectorKindArguments, SectorEditResult>(SectorCommandIds.SetKind, "SectorsSetKind", _services.SetKind);
        yield return Core<SetSectorFlagArguments, SectorEditResult>(SectorCommandIds.SetFlag, "SectorsSetFlag", _services.SetFlag);
        yield return Core<SetDiagonalArguments, SectorEditResult>(SectorCommandIds.SetDiagonal, "SectorsSetDiagonal", _services.SetDiagonal);
        yield return Core<SectorAreaArguments, SectorEditResult>(SectorCommandIds.ToggleForceFloorSolid, "SectorsToggleForceFloorSolid", _services.ToggleForceFloorSolid);
    }
}
