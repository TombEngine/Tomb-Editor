#nullable enable

using System.Collections.Generic;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.SectorEditing;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.CopyPaste;

/// <summary>Copies, cuts and pastes the selected sectors for the interactive commands of the Clipboard group (<see cref="ClipboardInteractiveCommands"/>).</summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="rebuild">Rebuilds the geometry of rooms.</param>
/// <param name="text">The texts of the program, or <see langword="null"/> for the texts of a language service of its own.</param>
internal sealed class SectorClipboard(
    LevelSession session,
    ISelectionService selection,
    ILevelDocument document,
    EditorUndoManager history,
    INotificationService notifications,
    RoomRebuild rebuild,
    ILocalizationService? text = null)
{
    private readonly ILocalizationService _text = text ?? new LocalizationService();

    /// <summary>Copies the selected sectors, or tells the user that they are not a rectangle.</summary>
    /// <returns><see langword="true"/> when the clipboard holds them; only then may a cut flatten them.</returns>
    public bool TryCopySelected()
    {
        if (!RectangularRegion.TryRequire(notifications, selection.Sectors.Region, "Copying sectors", out RectangleInt2 area) || selection.Room is not { } room)
            return false;

        ClipboardHelper.Copy(new SectorsClipboardData(room, area));

        return true;
    }

    /// <summary>Gives the selected sectors a flat floor and ceiling, as one undo step.</summary>
    public void FlattenSelected()
    {
        if (selection.Room is not { } room)
            return;

        SectorRegion region = selection.Sectors.Region;

        history.PushGeometryChanged(room);
        SurfaceHeightEdits.Flatten(room, region, null, false, true);
        SectorShapeEdits.SetSurface(room, region, false);
        SectorShapeEdits.SetSurface(room, region, true);
        SurfaceHeightEdits.Flatten(room, region, null, true, true);
        rebuild.RebuildArea(room, region.Bounds);
    }

    /// <summary>
    /// Pastes sectors from the first selected sector on, as one undo step. One selected sector, or none, takes them all; several take only what lies within the selection. Nothing happens when no
    /// sector is left within the border walls, or when only border walls are left for sectors that are none. A message refuses sectors with data that this version does not know, because the level
    /// would be saved without it.
    /// </summary>
    /// <param name="data">The copied sectors.</param>
    /// <returns><see langword="false"/> when no sector could be pasted; a refusal is told already.</returns>
    public bool Paste(SectorsClipboardData data)
    {
        if (selection.Room is not { } room)
            return false;

        SectorSelection selected = selection.Sectors;

        return Paste(room, selected.Bounds.Start, selected.Empty || selected.Single ? null : selected.Region, data);
    }

    /// <summary>Gets the sectors that a paste into a room covers.</summary>
    /// <param name="room">The room.</param>
    /// <param name="corner">The sector that takes the first copied sector.</param>
    /// <param name="within">The sectors that the paste may change, or <see langword="null"/> for all.</param>
    /// <param name="copied">The copied sectors.</param>
    /// <returns>The area, or <see langword="null"/> when no sector would change: none is left within the border walls, or only border walls are left for sectors that are none.</returns>
    public static RectangleInt2? GetArea(Room room, VectorInt2 corner, SectorRegion? within, Sector[,] copied)
        => SectorPaste.GetArea(room, corner, new VectorInt2(copied.GetLength(0), copied.GetLength(1))) is { } area && SectorPaste.TakesAny(room, area, within, copied) ? area : null;

    /// <summary>Pastes sectors into a room, as one undo step. Nothing happens when <see cref="GetArea"/> finds no sector, and a message refuses sectors with data that this version does not know.</summary>
    /// <param name="room">The room.</param>
    /// <param name="corner">The sector that takes the first copied sector.</param>
    /// <param name="within">The sectors that the paste may change, or <see langword="null"/> for all.</param>
    /// <param name="data">The copied sectors.</param>
    /// <returns><see langword="false"/> when no sector could be pasted; a refusal is told already.</returns>
    public bool Paste(Room room, VectorInt2 corner, SectorRegion? within, SectorsClipboardData data)
    {
        Sector[,] copied = data.GetSectors(session.Level.Settings.Textures, out bool hasUnknownData);

        if (GetArea(room, corner, within, copied) is not { } area)
            return false;

        if (hasUnknownData)
        {
            notifications.Refuse(_text["~TombEditor.Clipboard.NewerSectors"], PopupType.Warning);
            return true;
        }

        history.PushGeometryChanged(room);
        SectorPaste.Apply(session.Level, room, area, within, copied);
        rebuild.RebuildArea(room, area);

        foreach (Room neighbor in SectorPaste.GetNeighborsTouched(room, area))
            document.AnnounceRoomGeometryChange(neighbor);

        document.AnnounceRoomSectorPropertiesChange(room);

        return true;
    }

    /// <summary>
    /// Pastes only the textures of copied sectors, as one undo step, on the sectors where <see cref="Paste"/> puts the sectors, and on the border walls. The shape and the light of the room stay
    /// as they are. A message tells how many faces were left out. A paste that changes nothing makes no undo step.
    /// </summary>
    /// <param name="data">The copied sectors.</param>
    public void PasteTextures(SectorsClipboardData data)
    {
        if (selection.Room is not { } room)
            return;

        SectorSelection selected = selection.Sectors;
        SectorRegion? within = selected.Empty || selected.Single ? null : selected.Region;
        FaceTexturePlan plan = SectorTexturePaste.Plan(room, selected.Bounds.Start, within, data.GetDrawnFaces(session.Level.Settings.Textures));

        if (plan.Writes.Count > 0)
        {
            history.PushGeometryChanged(room);
            FaceTextureCopy.Apply(room, plan);
            document.AnnounceRoomTextureChange(room);
        }

        if (Describe(plan) is { } message)
            notifications.NotifyOrClear(message, PopupType.Info);
    }

    private string? Describe(FaceTexturePlan plan)
    {
        List<string> lines = [];

        if (plan.NotDrawn > 0)
            lines.Add(_text.Format("~TombEditor.PasteTextures.NotDrawn", plan.NotDrawn));

        if (plan.WithoutTexture > 0)
            lines.Add(_text.Format("~TombEditor.PasteTextures.WithoutTexture", plan.WithoutTexture));

        if (plan.Writes.Count == 0 && lines.Count == 0)
            lines.Add(_text["~TombEditor.PasteTextures.NothingChanged"]);

        return lines.Count > 0 ? string.Join("\n", lines) : null;
    }
}
