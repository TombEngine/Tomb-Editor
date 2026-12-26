#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Windows;
using TombEditor.Rendering;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Graphics.Text;
using TombLib.Utils;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;

namespace TombEditor.Controls.Panel3D;

// What the user sees in the view, for whoever asks: the last drawn frame, what is under a place of it, and where the pointer was.
internal partial class Panel3D
{
    private static readonly Vector4 s_markColor = new(1.0f, 1.0f, 0.0f, 1.0f);
    private static readonly Vector2 s_markOffset = new(8.0f, 8.0f);

    private readonly PointerTrail _pointerTrail = new(TimeProvider.System);

    // The size and the camera of the last drawn frame, next to its matrix.
    private Size _displayedSize;
    private ViewCameraMode _displayedCameraMode;
    private Vector3? _displayedPivot;

    // Grows with each change of the level that the view can show.
    private int _levelRevision;

    private ViewSnapshot DisplayedView => new(_viewProjection, _displayedSize.Width, _displayedSize.Height, _selection.Value.Room!, _levelRevision);

    /// <inheritdoc/>
    public ViewFrame? Read()
    {
        if (!IsVisible || _displayedSize.Width <= 0 || _displayedSize.Height <= 0 || _selection.Value.Room is null)
            return null;

        if (Window.GetWindow(this) is null or { WindowState: WindowState.Minimized })
            return null;

        // The rooms of the frame can be gone since it was drawn.
        CollectVisibleRooms();

        ViewSnapshot view = DisplayedView;

        return new ViewFrame(_document.Value.Level, view, _displayedCameraMode, _displayedPivot, _modes.Mode, GetShownOptions(), _pointerTrail.GetLast(view), _pointerTrail.GetRest(view), _pointerTrail.IsAiming, IsSelectionInView(view));
    }

    /// <inheritdoc/>
    public ViewHit Pick(Ray ray)
    {
        PickingResult? first = DoPicking(ray, pickAnyRoom: true, onlyLook: true);

        return first is PickingResultObject { ObjectInstance: { } instance }
            ? new ViewHit(new ViewObjectHit(instance, first.Distance), PickFace(ray))
            : new ViewHit(null, ToFaceHit(first));
    }

    /// <inheritdoc/>
    public ViewFaceHit? PickFace(Ray ray)
        => ToFaceHit(DoPicking(ray, pickAnyRoom: true, skipObjects: true, onlyLook: true));

    /// <inheritdoc/>
    public ImageC Draw(IRhiDevice device, int width, int height, IReadOnlyList<ViewMark> marks)
    {
        Room[] rooms = [.. CollectVisibleRooms()];
        var size = new Size(width, height);
        List<TextLabel> labels = [.. BuildSceneLabels(rooms, out var heightLine)];

        foreach (ViewMark mark in marks)
            labels.Add(TextLabel.Screen(mark.Label, mark.Position + s_markOffset, s_markColor, true, Vector2.Zero));

        // The camera of the view can have moved on since the frame, and the preview of a flyby camera is not in it at all.
        ViewCamera shown = ViewCamera.FromViewProjection(_viewProjection);
        var camera = new FreeCamera(shown.Position, 0.0f, 0.0f, 0.0f, 0.0f, Camera.FieldOfView);
        RenderScene scene = CreateScene(rooms, camera, size, labels, heightLine);

        return new LevelLookRenderer(device).Render(scene, rooms, ClearColor, _settings.Get(ViewportSettings.SafeMode), View.Antialias);
    }

    private static ViewFaceHit? ToFaceHit(PickingResult? hit)
        => hit is PickingResultSector sector ? new ViewFaceHit(sector.Room, sector.Pos, sector.Face, sector.Distance) : null;

    private void RememberPointer(Point location, bool pressed)
    {
        // The pointer is hidden while the camera flies, and a preview ends with the first click.
        if (_displayedSize.IsEmpty || _viewport.FlyMode || _viewport.CameraPreview != CameraPreviewType.None)
            return;

        var pixel = new Vector2(location.X, location.Y);

        if (pressed)
            _pointerTrail.Press(pixel, DisplayedView);
        else
            _pointerTrail.Move(pixel, DisplayedView);
    }

    private bool? IsSelectionInView(ViewSnapshot view)
    {
        ISelectionService selection = _selection.Value;
        IReadOnlyList<ObjectInstance> objects = selection.GetSingleObjects();
        bool hasSectors = selection.Room is not null && selection.Sectors.Valid;

        if (objects.Count == 0 && !hasSectors)
            return null;

        return hasSectors && selection.Sectors.Region.Cells.Any(cell => IsSectorInView(view, selection.Room!, cell.Position)) || objects.Any(instance => IsObjectInView(view, instance));
    }

    private static bool IsObjectInView(ViewSnapshot view, ObjectInstance instance) => instance switch
    {
        PositionBasedObjectInstance placed => view.Contains(placed.WorldPosition),
        SectorBasedObjectInstance { Room: { } room } area => new SectorRegion(area.Area).Cells.Any(cell => IsSectorInView(view, room, cell.Position)),
        _ => false
    };

    // The middle and the corners of the floor and the ceiling.
    private static bool IsSectorInView(ViewSnapshot view, Room room, VectorInt2 position)
    {
        if (room.GetSectorTry(position) is not { } sector)
            return false;

        return IsSurfaceInView(sector.Floor) || IsSurfaceInView(sector.Ceiling);

        bool IsSurfaceInView(SectorSurface surface)
            => IsPointInView(0.0f, surface.XnZn, 0.0f) || IsPointInView(1.0f, surface.XpZn, 0.0f) || IsPointInView(0.0f, surface.XnZp, 1.0f) || IsPointInView(1.0f, surface.XpZp, 1.0f)
                || IsPointInView(0.5f, (surface.XnZn + surface.XpZn + surface.XnZp + surface.XpZp) * 0.25f, 0.5f);

        bool IsPointInView(float right, float height, float forward)
            => view.Contains(room.WorldPos + new Vector3((position.X + right) * Level.SectorSizeUnit, height, (position.Y + forward) * Level.SectorSizeUnit));
    }

    private List<ViewOption> GetShownOptions()
    {
        var options = new List<ViewOption>();

        Add(ViewOption.AllRooms, ShowAllRooms);
        Add(ViewOption.Portals, ShowPortals);
        Add(ViewOption.HiddenRoomsFaded, DisablePickingForHiddenRooms);
        Add(ViewOption.Moveables, ShowMoveables);
        Add(ViewOption.Statics, ShowStatics);
        Add(ViewOption.ImportedGeometry, ShowImportedGeometry);
        Add(ViewOption.ImportedGeometryNotPicked, DisablePickingForImportedGeometry);
        Add(ViewOption.OtherObjects, ShowOtherObjects);
        Add(ViewOption.GhostBlocks, ShowGhostBlocks);
        Add(ViewOption.Volumes, ShowVolumes);
        Add(ViewOption.Horizon, ShowHorizon);
        Add(ViewOption.LightingOnWhite, ShowLightingWhiteTextureOnly);
        Add(ViewOption.TransparentFacesHidden, HideTransparentFaces);
        Add(ViewOption.SlideDirections, ShowSlideDirections);
        Add(ViewOption.IllegalSlopes, ShowIllegalSlopes);
        Add(ViewOption.SeamCracks, ShowSeamCracks);

        return options;

        void Add(ViewOption option, bool shown)
        {
            if (shown)
                options.Add(option);
        }
    }
}
