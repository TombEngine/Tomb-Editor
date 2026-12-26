#nullable enable

using Nickelony.Toolkit.Commands;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Rendering;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The core of <c>view.current</c> over the 3D view (<see cref="IViewReader"/>). The camera, the rays and the picture all come from the matrix of the last drawn frame, which has the same
/// meaning for the orbit camera, the fly camera and a preview, and the rays pick by the rules of the pointer.
/// </summary>
/// <param name="view">Reads the 3D view.</param>
/// <param name="devices">Gives the graphics device of the calling thread, for the picture.</param>
/// <param name="time">The clock, or <see langword="null"/> for that of the system.</param>
public sealed class CurrentViewServices(IViewReader view, IGraphicsDeviceSource devices, TimeProvider? time = null) : ICurrentViewServices
{
    /// <summary>The most places that a call can ask about.</summary>
    public const int MaxPoints = 16;

    /// <summary>The most faces that an answer lists.</summary>
    public const int MaxFaces = 20;

    // About how many rays find the faces that fill the view.
    private const int GridRays = 1000;

    // How far behind a face that lets the view through the search goes on, in world units.
    private const float PastFace = 2.0f;

    // The half of a cross in the picture, in pixels.
    private const int CrossRadius = 7;

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <inheritdoc />
    public CurrentViewAnswer Read(CurrentViewArguments arguments)
    {
        if (arguments.Faces is < 0 or > MaxFaces)
            throw new CommandInvalidArgumentsException($"faces is {arguments.Faces}, not from 0 to {MaxFaces}.");

        if (arguments.Points is { Count: > MaxPoints })
            throw new CommandInvalidArgumentsException($"Ask about at most {MaxPoints} points in one call.");

        if (view.Read() is not { } frame)
            throw new CommandRefusedException("The user sees no 3D view now: the 2D map is open or the window is minimized. Read view.selection for what the user has selected, or ask the user to show the 3D view.", PopupType.Error);

        ViewSnapshot shown = frame.View;
        (int imageWidth, int imageHeight) = FitPicture(shown);
        Vector2[]? points = arguments.Points is null ? null : [.. arguments.Points.Select(point => ToPixel(point, arguments.PointsIn, shown, imageWidth, imageHeight))];

        var reading = new Reading(view, frame);
        var middle = new Vector2(shown.Width * 0.5f, shown.Height * 0.5f);
        (IReadOnlyList<SeenFaceShare> faces, int moreFaces) = FindFaces(reading, shown, arguments.Faces);
        bool sameRest = frame.Pointer is { } pointer && frame.Rest is { } rest && rest.Pixel == pointer.Pixel && rest.View.LooksLike(pointer.View);

        var result = new CurrentViewResult(
            reading.DescribeCamera(),
            frame.Mode,
            RoomLookup.GetSlot(frame.Level, shown.Room),
            frame.Options,
            shown.Width,
            shown.Height,
            reading.Look(shown, middle),
            frame.Pointer is { } last ? DescribePointer(reading, last, shown) : null,
            frame.Rest is { } rested && !sameRest ? DescribePointer(reading, rested, shown) : null,
            frame.IsAiming,
            frame.IsSelectionInView,
            points is null ? null : [.. points.Select(point => reading.Look(shown, point))],
            faces,
            moreFaces,
            string.Empty);

        string fingerprint = QueryFingerprint.Of(result with { Pointer = null, Rest = null, Aiming = false, SelectionInView = null, Points = null });

        result = result with { Fingerprint = fingerprint };

        if (!arguments.Picture)
            return new CurrentViewAnswer(result, null);

        IReadOnlyList<ViewMark> marks = arguments.Mark ? GetMarks(frame, middle, points, imageWidth, imageHeight) : [];

        return new CurrentViewAnswer(result with { Image = $"view-{fingerprint}.png", ImageWidth = imageWidth, ImageHeight = imageHeight }, Draw(imageWidth, imageHeight, marks));
    }

    private SeenPointer DescribePointer(Reading reading, ViewPointer pointer, in ViewSnapshot shown)
    {
        bool viewChanged = !pointer.View.LooksLike(shown);
        double seconds = Math.Max(0.0, (_time.GetUtcNow() - pointer.Time).TotalSeconds);

        return new SeenPointer(
            pointer.Inside,
            Math.Round(seconds, 1),
            viewChanged,
            pointer.View.LevelRevision != shown.LevelRevision,
            viewChanged ? Reading.ToPoint(ViewCamera.FromViewProjection(pointer.View.ViewProjection).Position) : null,
            reading.Look(pointer.View, pointer.Pixel));
    }

    private static (IReadOnlyList<SeenFaceShare> Faces, int More) FindFaces(Reading reading, in ViewSnapshot shown, int count)
    {
        if (count == 0)
            return ([], 0);

        int columns = Math.Clamp((int)MathF.Round(MathF.Sqrt(GridRays * (float)shown.Width / shown.Height)), 8, 125);
        int rows = Math.Clamp(GridRays / columns, 8, 125);
        var hits = new Dictionary<SeenFaceKey, int>();

        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                var pixel = new Vector2((column + 0.5f) * shown.Width / columns, (row + 0.5f) * shown.Height / rows);

                if (reading.PickFace(shown.GetRay(pixel)) is { } hit)
                {
                    var key = new SeenFaceKey(hit.Room, hit.Sector, hit.Face);

                    hits[key] = hits.GetValueOrDefault(key) + 1;
                }
            }
        }

        float all = columns * rows;

        SeenFaceShare[] listed =
        [
            .. hits
                .Select(pair => new SeenFaceShare(reading.GetSlot(pair.Key.Room), pair.Key.Sector.X, pair.Key.Sector.Y, pair.Key.Face, MathF.Round(pair.Value * 100.0f / all, 1)))
                .OrderByDescending(static face => face.Percent)
                .ThenBy(static face => face.Room)
                .ThenBy(static face => face.X)
                .ThenBy(static face => face.Z)
                .ThenBy(static face => face.Face)
                .Take(count)
        ];

        return (listed, hits.Count - listed.Length);
    }

    private static Vector2 ToPixel(ViewPoint point, ViewPointUnit unit, in ViewSnapshot shown, int imageWidth, int imageHeight)
    {
        (float width, float height) = unit switch
        {
            ViewPointUnit.Part => (1.0f, 1.0f),
            ViewPointUnit.Picture => (imageWidth, imageHeight),
            _ => (shown.Width, shown.Height)
        };

        if (!(point.X >= 0.0f && point.X <= width && point.Y >= 0.0f && point.Y <= height))
        {
            string hint = unit == ViewPointUnit.Part ? " Give pointsIn (picture or view) for pixels." : string.Empty;

            throw new CommandInvalidArgumentsException(FormattableString.Invariant($"The point ({point.X}, {point.Y}) is outside the view, which is {width} wide and {height} high in this unit.{hint}"));
        }

        return new Vector2(point.X / width * shown.Width, point.Y / height * shown.Height);
    }

    // The size of the picture: that of the view, made smaller to the longest edge of a picture. A view with an extreme shape keeps the shortest edge.
    private static (int Width, int Height) FitPicture(in ViewSnapshot shown)
    {
        float scale = Math.Min(1.0f, (float)LevelLookRenderer.MaxEdge / Math.Max(shown.Width, shown.Height));

        return (Fit(shown.Width), Fit(shown.Height));

        int Fit(int edge)
            => Math.Clamp((int)MathF.Round(edge * scale), LevelLookRenderer.MinEdge, LevelLookRenderer.MaxEdge);
    }

    private static List<ViewMark> GetMarks(ViewFrame frame, Vector2 middle, Vector2[]? points, int imageWidth, int imageHeight)
    {
        ViewSnapshot shown = frame.View;
        var scale = new Vector2((float)imageWidth / shown.Width, (float)imageHeight / shown.Height);
        var marks = new List<ViewMark> { new(middle * scale, "middle") };

        // A place that the camera has left since is somewhere else in this picture.
        if (frame.Pointer is { } pointer && pointer.View.LooksLike(shown))
            marks.Add(new ViewMark(pointer.Pixel * scale, "pointer"));

        if (frame.Rest is { } rest && rest.View.LooksLike(shown) && rest.Pixel != frame.Pointer?.Pixel)
            marks.Add(new ViewMark(rest.Pixel * scale, "rest"));

        for (int index = 0; index < points?.Length; index++)
            marks.Add(new ViewMark(points[index] * scale, (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)));

        return marks;
    }

    private ReadOnlyMemory<byte> Draw(int width, int height, IReadOnlyList<ViewMark> marks)
    {
        ImageC image = view.Draw(GetDevice(), width, height, marks);

        foreach (ViewMark mark in marks)
            DrawCross(image, mark.Position);

        using var stream = new MemoryStream();

        image.SavePngToStreamFast(stream);

        return stream.ToArray();
    }

    // An open cross, dark beside bright, which leaves the marked pixel and its neighbors as they are.
    private static void DrawCross(ImageC image, Vector2 position)
    {
        int x = Math.Clamp((int)position.X, 0, image.Width - 1);
        int y = Math.Clamp((int)position.Y, 0, image.Height - 1);

        for (int step = 3; step <= CrossRadius; step++)
        {
            Paint(x - step, y, x - step, y + 1);
            Paint(x + step, y, x + step, y + 1);
            Paint(x, y - step, x + 1, y - step);
            Paint(x, y + step, x + 1, y + step);
        }

        void Paint(int brightX, int brightY, int darkX, int darkY)
        {
            Set(brightX, brightY, 255, 255);
            Set(darkX, darkY, 0, 0);
        }

        void Set(int pixelX, int pixelY, byte red, byte green)
        {
            if (pixelX >= 0 && pixelY >= 0 && pixelX < image.Width && pixelY < image.Height)
                image.SetPixel(pixelX, pixelY, red, green, 0);
        }
    }

    private IRhiDevice GetDevice()
    {
        try
        {
            return devices.Get();
        }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException or DllNotFoundException or EntryPointNotFoundException)
        {
            s_logger.Warn(exception, "An agent asked for a picture of the view, but the graphics device is not available.");

            throw new CommandRefusedException("The graphics device of the editor is not available, so no picture can be drawn; ask again without picture: " + exception.Message, PopupType.Error);
        }
    }

    private readonly record struct SeenFaceKey(Room Room, VectorInt2 Sector, SectorFace Face);

    // Describes what the rays of one frame hit, with the lists of the level that the descriptions need.
    private sealed class Reading(IViewReader view, ViewFrame frame)
    {
        private readonly ObjectAddressBook _objects = new(frame.Level);
        private readonly List<LevelTexture> _textures = frame.Level.Settings.Textures;

        public static WorldPoint ToPoint(Vector3 point)
            => new(MathF.Round(point.X, 1), MathF.Round(point.Y, 1), MathF.Round(point.Z, 1));

        public int GetSlot(Room room)
            => RoomLookup.GetSlot(frame.Level, room);

        public ViewFaceHit? PickFace(Ray ray)
            => view.PickFace(ray);

        public SeenCamera DescribeCamera()
        {
            ViewCamera camera = ViewCamera.FromViewProjection(frame.View.ViewProjection);
            PointProbe probe = new LevelSpace(frame.Level).Probe(camera.Position);
            RoomCell? cell = probe.Place == PointPlace.Open ? probe.Cell : null;

            return new SeenCamera(
                frame.CameraMode,
                ToPoint(camera.Position),
                ToDirection(camera.Direction),
                RoundHeading(camera.HeadingDegrees),
                RoundAngle(camera.PitchDegrees),
                RoundAngle(camera.RollDegrees),
                RoundAngle(camera.FieldOfViewDegrees),
                frame.Pivot is { } pivot ? ToPoint(pivot) : null,
                frame.Pivot is { } center ? MathF.Round(Vector3.Distance(camera.Position, center), 1) : null,
                cell is { } inside ? GetSlot(inside.Room) : null,
                cell?.Room.Name,
                cell?.X,
                cell?.Z);
        }

        public SeenPlace Look(in ViewSnapshot shown, Vector2 pixel)
        {
            Ray ray = shown.GetRay(pixel);
            Vector3 camera = ViewCamera.FromViewProjection(shown.ViewProjection).Position;
            ViewHit hit = view.Pick(ray);
            SeenFace? face = hit.Face is { } first ? Describe(first, ray, camera) : null;
            SeenFace? behind = null;

            if (face is { InPortal: true } or { Texture.Invisible: true } && hit.Face is { } open)
            {
                var past = new Ray(ray.Position + ray.Direction * (open.Distance + PastFace), ray.Direction);

                behind = view.PickFace(past) is { } next ? Describe(next, past, camera) : null;
            }

            SeenObject? seen = hit.Object is { } instance ? Describe(instance, ray, camera) : null;

            return new SeenPlace(
                MathF.Round(pixel.X, 1),
                MathF.Round(pixel.Y, 1),
                ToDirection(ray.Direction),
                seen is not null ? SeenKind.Object : face is not null ? SeenKind.Face : SeenKind.Nothing,
                seen,
                face,
                behind);
        }

        private SeenObject? Describe(ViewObjectHit hit, in Ray ray, Vector3 camera)
        {
            if (_objects.Find(hit.Object) is not { } entry)
                return null;

            Vector3 point = ray.Position + ray.Direction * hit.Distance;

            return new SeenObject(entry.Summary, entry.Fingerprint, ToPoint(point), MathF.Round(Vector3.Distance(camera, point), 1));
        }

        private SeenFace Describe(ViewFaceHit hit, in Ray ray, Vector3 camera)
        {
            (Room room, VectorInt2 sector, SectorFace face, float distance) = hit;
            Vector3 point = ray.Position + ray.Direction * distance;
            TextureArea texture = room.Sectors[sector.X, sector.Y].GetFaceTexture(face);

            return new SeenFace(
                GetSlot(room),
                room.Name,
                sector.X,
                sector.Y,
                face,
                ToPoint(point),
                MathF.Round(Vector3.Distance(camera, point), 1),
                IsInPortal(room, sector, face),
                texture == TextureArea.None ? null : SectorServices.Describe(room, sector.X, sector.Y, face, texture, _textures));
        }

        private static bool IsInPortal(Room room, VectorInt2 sector, SectorFace face)
        {
            if (face is not (SectorFace.Floor or SectorFace.Floor_Triangle2 or SectorFace.Ceiling or SectorFace.Ceiling_Triangle2))
                return face.IsMiddleWall() && room.Sectors[sector.X, sector.Y].WallPortal is not null;

            if (SurfaceTriangles.Of(room, sector.X, sector.Y, face is SectorFace.Floor or SectorFace.Floor_Triangle2) is not { } triangles)
                return false;

            SurfaceTriangle triangle = triangles.First.Face == face ? triangles.First : triangles.Second;

            return triangle.Kind == TriangleKind.Portal || (triangles.IsOneFace && triangles.Difference == TriangleDifference.Portal);
        }

        private static SeenDirection ToDirection(Vector3 direction)
            => new(MathF.Round(direction.X, 4), MathF.Round(direction.Y, 4), MathF.Round(direction.Z, 4));

        // Adding 0 turns a negative zero into 0.
        private static float RoundAngle(float degrees)
            => MathF.Round(degrees, 2) + 0.0f;

        private static float RoundHeading(float degrees)
            => RoundAngle(degrees) is var rounded && rounded >= 360.0f ? 0.0f : rounded;
    }
}
