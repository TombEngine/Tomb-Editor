#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;
using WadTool.Documents;
using WadTool.History;
using WadTool.Sessions;

namespace WadTool.Operations;

/// <summary>
/// Changes the objects of the destination wad without a dialog.
/// </summary>
/// <remarks>
/// <para>
/// Every change is one recorded step of <see cref="WadHistory"/> and tells the document state of the destination about it. A change checks its arguments before the step begins and throws
/// <see cref="ArgumentException"/> for a bad argument and <see cref="InvalidOperationException"/> for a state that does not allow it; nothing has changed then.
/// </para>
/// <para>
/// An object is never changed in place: the change puts a new instance into the slot (see <see cref="WadObjectEdits"/>), so the step can put the old one back.
/// </para>
/// </remarks>
public sealed class WadContentService
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly IWadWorkspace _workspace;
    private readonly Configuration _configuration;
    private readonly TombEngineReferenceWad _referenceWad;

    /// <summary>Initializes a new instance of the <see cref="WadContentService"/> class.</summary>
    /// <param name="workspace">
    /// The open wads that the operations read and change; the undo history of the session of the destination records every change, and its document state is told of it.
    /// </param>
    /// <param name="configuration">The configuration, which gives the rules of a copy.</param>
    /// <param name="referenceWad">The reference wad that a copy into a wad of the newer engine converts with.</param>
    public WadContentService(IWadWorkspace workspace, Configuration configuration, TombEngineReferenceWad referenceWad)
    {
        _workspace = workspace;
        _configuration = configuration;
        _referenceWad = referenceWad;
    }

    /// <summary>Gets an open wad.</summary>
    /// <param name="area">The wad.</param>
    /// <returns>The wad.</returns>
    /// <exception cref="InvalidOperationException">The wad is not open.</exception>
    public Wad2 RequireWad(WadArea area)
        => _workspace.Get(area)?.Wad ?? throw new InvalidOperationException(area == WadArea.Source ? "No source wad is open." : "No destination wad is open.");

    /// <summary>Gets an object of an open wad.</summary>
    /// <param name="area">The wad.</param>
    /// <param name="id">The object.</param>
    /// <returns>The object.</returns>
    /// <exception cref="InvalidOperationException">The wad is not open.</exception>
    /// <exception cref="ArgumentException">The wad has no object with the id.</exception>
    public IWadObject RequireObject(WadArea area, IWadObjectId id)
    {
        var wad = RequireWad(area);

        return wad.TryGet(id) ?? throw new ArgumentException("The " + (area == WadArea.Source ? "source" : "destination") + " wad has no object in the slot " + id.ToString(wad.GameVersion) + ".");
    }

    /// <summary>Creates an object in a free slot of the destination wad.</summary>
    /// <param name="id">The slot.</param>
    /// <exception cref="InvalidOperationException">No destination wad is open.</exception>
    /// <exception cref="ArgumentException">The slot is occupied.</exception>
    public void CreateObject(IWadObjectId id)
    {
        var wad = RequireWad(WadArea.Destination);

        if (wad.Contains(id))
            throw new ArgumentException("The slot " + id.ToString(wad.GameVersion) + " is already occupied.");

        var wadObject = WadObjectEdits.CreateEmpty(id);

        Record("StepCreateObject", () => WadObjectEdits.Replace(wad, wadObject));
    }

    /// <summary>Checks a copy into the destination wad and chooses its slots; nothing changes. The copy of the window plans first and asks about the character object after.</summary>
    /// <param name="from">The wad to copy from: the source, or the destination itself.</param>
    /// <param name="requests">The objects and their slots.</param>
    /// <param name="replace">Whether a copy may replace an object of the destination.</param>
    /// <param name="useReferenceLara">Whether Lara of an older game is to be replaced by the Lara of the reference wad, which the reference wad must then have.</param>
    /// <param name="into">What stands for the destination wad, or <see langword="null"/> for the wad itself.</param>
    /// <returns>The plan, with the reference wad of a conversion to the newer engine.</returns>
    /// <exception cref="InvalidOperationException">A wad is not open, or the reference Lara is missing.</exception>
    /// <exception cref="ArgumentException">The plan is not possible (see <see cref="WadObjectCopy.Plan"/>).</exception>
    internal CopyPlan PlanCopy(WadArea from, IReadOnlyList<CopyRequest> requests, bool replace, bool useReferenceLara, Wad2? into = null)
        => WadObjectCopy.Plan(RequireWad(from), into ?? RequireWad(WadArea.Destination), requests, replace, useReferenceLara, _referenceWad.Path);

    /// <summary>
    /// Carries out a plan of <see cref="PlanCopy"/> as one recorded step, and packs the textures of the copies when the options ask for it. The trees and the previews are told of the change
    /// also when the copy fails halfway: the objects that were copied before the failure are in the wad, and the step holds them.
    /// </summary>
    /// <param name="from">The wad that the plan reads.</param>
    /// <param name="plan">The plan.</param>
    /// <param name="useReferenceLara">Whether Lara of an older game is replaced by the Lara of the reference wad.</param>
    /// <param name="into">What stands for the destination wad, or <see langword="null"/> for the wad itself.</param>
    /// <returns>Whether the textures of the copies were packed.</returns>
    /// <exception cref="InvalidOperationException">A wad is not open.</exception>
    internal bool RunCopy(WadArea from, CopyPlan plan, bool useReferenceLara)
    {
        _ = RequireWad(from);

        if (plan.Items.Count == 0)
            return false;

        return DestinationHistory.RunRecorded("StepCopyObjects", () =>
        {
            bool completed = false;

            try
            {
                bool packed = CopyObjects(from, plan, useReferenceLara);

                completed = true;

                return packed;
            }
            finally
            {
                try
                {
                    DestinationDocument.NotifyChanged();
                }
                catch (Exception exception) when (!completed)
                {
                    // The copy failed first, and that is the exception that the caller must see.
                    s_logger.Warn(exception, "The trees could not be told of a copy that failed halfway.");
                }
            }
        });
    }

    /// <summary>Carries out a plan of <see cref="PlanCopy"/> as a part of a change that the caller records and tells of.</summary>
    /// <param name="from">The wad that the plan reads.</param>
    /// <param name="plan">The plan.</param>
    /// <param name="useReferenceLara">Whether Lara of an older game is replaced by the Lara of the reference wad.</param>
    /// <param name="into">What stands for the destination wad, or <see langword="null"/> for the wad itself.</param>
    /// <returns>Whether the textures of the copies were packed.</returns>
    /// <exception cref="InvalidOperationException">A wad is not open.</exception>
    internal bool CopyObjects(WadArea from, CopyPlan plan, bool useReferenceLara, Wad2? into = null)
    {
        var destination = into ?? RequireWad(WadArea.Destination);

        WadObjectCopy.Copy(RequireWad(from), destination, plan, useReferenceLara);

        // The copies are new instances, so packing their textures in place is part of the step.
        return _configuration.Tool_AutoConsolidateTexturesOnCopy && WadMesh.ConsolidateTextures(
            WadObjectOperations.GatherObjectMeshes(destination, plan.Items.Select(static item => item.To), out _),
            0,
            WadObjectOperations.ConsolidateTexturePageSize);
    }

    /// <summary>Puts a new instance of an object into its slot of the destination wad as one step of the history.</summary>
    /// <param name="step">The key of the name of the step.</param>
    /// <param name="wad">The destination wad.</param>
    /// <param name="replacement">The new instance.</param>
    internal void Commit(string step, Wad2 wad, IWadObject replacement)
        => Record(step, () => WadObjectEdits.Replace(wad, replacement));

    // Every change checks that the destination is open before it begins, so its history and its document state are there.
    private WadSession Destination
        => _workspace.Destination ?? throw new InvalidOperationException("No destination wad is open.");

    private WadHistory DestinationHistory
        => WadHistory.Of(Destination);

    private WadDocumentState DestinationDocument
        => WadDocumentState.Of(Destination);

    private void Record(string step, Action change)
        => DestinationHistory.RunRecorded(step, () =>
        {
            change();

            DestinationDocument.NotifyChanged();

            return true;
        });
}
