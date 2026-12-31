using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DarkUI.WPF;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Features.Map2D;
using TombEditor.Navigation;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.WPF.Theming;

namespace TombEditor.Tests.Features.Map2D;

/// <summary>
/// The lines of the 2D map are whole pixels with closed corners at any zoom and scale of the screen. The classic look is the same in every theme, and the other look follows the theme at once.
/// </summary>
[TestClass]
[DoNotParallelize]
public class Panel2DMapDrawingTests
{
    private const int Width = 480;
    private const int Height = 400;

    [TestMethod]
    [DataRow(1.0, 4.3f)]
    [DataRow(1.25, 4.3f)]
    [DataRow(1.5, 4.3f)]
    [DataRow(1.0, 11.7f)]
    [DataRow(1.25, 11.7f)]
    [DataRow(1.5, 11.7f)]
    public void OutlinesAndGridLines_AreWholePixelsWithClosedCorners(double scale, float zoom)
        => WithMap((map, room, workspace) =>
        {
            SetLook(workspace, Map2DColors.Classic);

            Picture picture = Render(map, scale, zoom);

            // The room without its walls, with some of the sheet around it.
            Rect inner = map.ToVisualCoord(new Rectangle2(room.SectorPos.X + 1, room.SectorPos.Y + 1, room.SectorPos.X + room.NumXSectors - 1, room.SectorPos.Y + room.NumZSectors - 1));
            var around = Rect.Inflate(inner, 12.0, 12.0);
            var colors = new HashSet<Color>();
            int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;

            for (int y = (int)(around.Top * scale); y < (int)(around.Bottom * scale); y++)
            {
                for (int x = (int)(around.Left * scale); x < (int)(around.Right * scale); x++)
                {
                    Color color = picture[x, y];

                    _ = colors.Add(color);

                    if (color != Colors.Black)
                        continue;

                    (left, right) = (Math.Min(left, x), Math.Max(right, x));
                    (top, bottom) = (Math.Min(top, y), Math.Max(bottom, y));
                }
            }

            // The sheet, the grid, the room over each of them and the outline: a smeared line would add mixed colors.
            Assert.IsTrue(colors.Contains(Colors.LightGray), "The grid is there.");
            Assert.AreEqual(5, colors.Count, string.Join(", ", colors));

            foreach ((int x, int y) in new[] { (left, top), (right, top), (left, bottom), (right, bottom) })
                Assert.AreEqual(Colors.Black, picture[x, y], $"The corner {x},{y} is closed.");

            Assert.AreEqual(inner.Width * scale, right - left, 1.0);
            Assert.AreEqual(inner.Height * scale, bottom - top, 1.0);
        });

    [TestMethod]
    [DataRow(Map2DColors.Classic, 1.0, 1.7f)]
    [DataRow(Map2DColors.Classic, 1.25, 1.7f)]
    [DataRow(Map2DColors.Classic, 1.0, 0.7f)]
    [DataRow(Map2DColors.MatchTheme, 1.0, 1.7f)]
    [DataRow(Map2DColors.MatchTheme, 1.25, 1.7f)]
    [DataRow(Map2DColors.MatchTheme, 1.0, 0.7f)]
    public void FarOut_OnlyTheLineAtEachTenthSectorIsLeft_InBothDirections(Map2DColors look, double scale, float zoom)
        => WithMap((map, _, workspace) =>
        {
            SetLook(workspace, look);

            Picture picture = Render(map, scale, zoom);

            foreach (bool alongX in new[] { true, false })
            {
                List<(int Start, int Length, Color Color)> lines = GetLines(map, picture, scale, alongX);

                Assert.AreEqual(11, lines.Count, "The world has 100 sectors.");
                Assert.AreEqual(1, lines.Select(static line => (line.Length, line.Color)).Distinct().Count(), "The lines are the same.");

                int[] distances = [.. lines.Zip(lines.Skip(1), static (line, next) => next.Start - line.Start)];

                Assert.IsTrue(distances.Max() - distances.Min() <= 1, string.Join(", ", distances));
            }
        });

    [TestMethod]
    [DataRow(Map2DColors.Classic)]
    [DataRow(Map2DColors.MatchTheme)]
    public void TheLineAtEachSector_FadesOnTheWayOut(Map2DColors look)
        => WithMap((map, _, workspace) =>
        {
            SetLook(workspace, look);

            double[] contrasts = [.. new[] { 6.0f, 4.0f, 3.5f, 3.0f, 2.5f }.Select(zoom =>
            {
                Picture picture = Render(map, 1.0, zoom);

                return ColorContrast.GetRatio(GetLines(map, picture, 1.0, alongX: true)[5].Color, picture[2, 2]);
            })];

            Assert.AreEqual(contrasts[0], contrasts[1], "The lines have their full color before they come close.");

            for (int i = 2; i < contrasts.Length; i++)
                Assert.IsTrue(contrasts[i] < contrasts[i - 1], string.Join(", ", contrasts));
        });

    [TestMethod]
    public void TheClassicLook_IsTheSameInEveryTheme()
        => WithMap((map, _, workspace) =>
        {
            SetLook(workspace, Map2DColors.Classic);

            var pictures = new List<Picture>();

            try
            {
                foreach (Theme theme in new[] { Theme.Dark, Theme.Light, Theme.WinRoomEdit })
                {
                    ThemeManager.Apply(theme);
                    pictures.Add(Render(map, 1.0, 6.0f));
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }

            Picture first = pictures[0];

            foreach (Picture other in pictures)
                CollectionAssert.AreEqual(first.Pixels, other.Pixels);

            Assert.AreEqual(Colors.White, first[2, 2]);

            // The face of the bar is light, with marks that are darker, and the numbers beside it are dark on the white sheet.
            int[] face = [.. Enumerable.Range(40, Height - 80).Select(y => (int)first[Width - 28, y].G)];

            Assert.IsTrue(face.Max() > 170, $"The face is {face.Max()}.");
            Assert.IsTrue(face.Max() - face.Min() > 10, $"The marks are {face.Min()} on {face.Max()}.");

            int darkest = (from y in Enumerable.Range(45, Height - 90) from x in Enumerable.Range(Width - 80, 24) select (int)first[x, y].G).Min();

            Assert.IsTrue(darkest < 130, $"The darkest pixel of the numbers is {darkest}.");
        });

    [TestMethod]
    public void AShownMap_FollowsTheThemeAndTheSettingAtOnce()
        => WithMap((map, _, workspace) =>
        {
            workspace.Modes.SwitchMode(EditorMode.Map2D);

            // The bitmap of a test starts at the corner of the window.
            (map.HorizontalAlignment, map.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);

            using var shown = new ShownView(map);

            try
            {
                ThemeManager.Apply(Theme.Dark);
                AssertSheet(map, Theme.Dark, isDark: true);

                ThemeManager.Apply(Theme.Light);
                AssertSheet(map, Theme.Light, isDark: false);

                ThemeManager.Apply(Theme.Black);
                AssertSheet(map, Theme.Black, isDark: true);

                SetLook(workspace, Map2DColors.Classic);
                Assert.AreEqual(Colors.White, Snapshot(map)[2, 2], "Classic is white on Black too.");

                SetLook(workspace, Map2DColors.MatchTheme);
                workspace.Settings.SetAsync(ThemeSettings.Background2D, "#336699").Wait();
                workspace.Get<ISettingsAnnouncer>().AnnounceApplied();
                Assert.AreEqual(Color.FromRgb(0x33, 0x66, 0x99), Snapshot(map)[2, 2], "A background of the user is used as it is.");

                // The map is hidden in the other modes.
                workspace.Modes.SwitchMode(EditorMode.Geometry);
                map.Visibility = Visibility.Collapsed;
                ShownView.Pump();
                SetLook(workspace, Map2DColors.Classic);
                workspace.Settings.SetAsync(ThemeSettings.Background2D, ThemeSettings.Background2D.Default).Wait();
                workspace.Get<ISettingsAnnouncer>().AnnounceApplied();
                map.Visibility = Visibility.Visible;
                workspace.Modes.SwitchMode(EditorMode.Map2D);
                Assert.AreEqual(Colors.White, Snapshot(map)[2, 2], "A change while the map was hidden.");
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });

    [TestMethod]
    public void TwoPortalRooms_HaveDotsOfWholePixelsBetweenThem()
        => WithMap((map, room, workspace) =>
        {
            SetLook(workspace, Map2DColors.Classic);

            Level level = workspace.Level;
            var above = new Room(level, 10, 8, Vector3.One) { Position = new VectorInt3(room.Position.X, 0, room.Position.Z + room.NumZSectors - 2) };

            level.Rooms[Array.IndexOf(level.Rooms, null)] = above;
            _ = room.AddObject(level, new PortalInstance(new RectangleInt2(3, room.NumZSectors - 1, 6, room.NumZSectors - 1), PortalDirection.WallPositiveZ, above));

            Picture picture = Render(map, 1.25, 9.0f);
            Point start = map.ToVisualCoord(new Vector2(room.SectorPos.X + 3, room.SectorPos.Y + room.NumZSectors - 1));
            int row = (int)Math.Floor((start.Y * 1.25) + 0.5);
            int first = (int)Math.Floor((start.X * 1.25) + 0.5);
            bool[] dots = [.. Enumerable.Range(first + 1, 30).Select(x => picture[x, row].R < 60)];

            for (int i = 1; i < dots.Length; i++)
                Assert.AreNotEqual(dots[i - 1], dots[i], $"The dots and the gaps are one pixel each ({string.Concat(dots.Select(static dot => dot ? '#' : '.'))}).");
        });

    // The lines of the grid across a row or a column of sectors without a room and without a line of its own.
    private static List<(int Start, int Length, Color Color)> GetLines(Panel2DMap map, Picture picture, double scale, bool alongX)
    {
        Rect world = map.ToVisualCoord(new Rectangle2(-2.0f, -2.0f, 102.0f, 102.0f));
        Point across = map.ToVisualCoord(new Vector2(25.5f, 25.5f));
        (double from, double to) = alongX ? (world.Left, world.Right) : (world.Top, world.Bottom);
        var lines = new List<(int Start, int Length, Color Color)>();
        Color last = picture[2, 2];

        for (int i = Math.Max(0, (int)(from * scale)); i < Math.Min(to, (alongX ? Width : Height) - 1.0) * scale; i++)
        {
            Color color = alongX ? picture[i, (int)(across.Y * scale)] : picture[(int)(across.X * scale), i];

            if (color == picture[2, 2])
            {
                last = color;
                continue;
            }

            if (color == last)
                lines[^1] = lines[^1] with { Length = lines[^1].Length + 1 };
            else
                lines.Add((i, 1, color));

            last = color;
        }

        return lines;
    }

    private static void AssertSheet(Panel2DMap map, Theme theme, bool isDark)
        => Assert.AreEqual(isDark, ColorContrast.GetLuminance(Snapshot(map)[2, 2]) < 0.18, $"The sheet of {theme}.");

    // The change of the settings as the Options window makes it.
    private static void SetLook(Workspace workspace, Map2DColors look)
    {
        workspace.Settings.SetAsync(ThemeSettings.Map2D, look).Wait();
        workspace.Get<ISettingsAnnouncer>().AnnounceApplied();
    }

    private static void WithMap(Action<Panel2DMap, Room, Workspace> body)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            Workspace workspace = rig.Workspace;
            var room = new Room(workspace.Level, 10, 8, Vector3.One) { Position = new VectorInt3(43, 0, 44) };

            Array.Clear(workspace.Level.Rooms);
            workspace.Level.Rooms[0] = room;

            // A pillar, a wall at the edge and one in a corner.
            foreach ((int x, int z) in new[] { (4, 3), (1, 5), (6, 6) })
                room.Sectors[x, z].Type = SectorType.Wall;

            workspace.Get<RoomNavigation>().SelectRoom(room);

            using Panel2DMap map = workspace.Attached(new Panel2DMap { Width = Width, Height = Height });

            // The map takes the size of the world and the range of the depth bar from this event.
            workspace.Document.AnnounceGameVersionChange();
            body(map, room, workspace);
        });

    private static Picture Render(Panel2DMap map, double scale, float zoom)
    {
        VisualTreeHelper.SetRootDpi(map, new DpiScale(scale, scale));
        map.Measure(new Size(Width, Height));
        map.Arrange(new Rect(0.0, 0.0, Width, Height));

        // The first layout shows the whole world.
        map.UpdateLayout();
        map.ViewScale = zoom;
        map.ViewPosition = new Vector2(48.37f, 48.61f);
        map.InvalidateVisual();

        return Snapshot(map, scale);
    }

    // What the map shows; it draws again only when it asked for that.
    private static Picture Snapshot(Panel2DMap map, double scale = 1.0)
    {
        map.UpdateLayout();

        var bitmap = new RenderTargetBitmap((int)(Width * scale), (int)(Height * scale), 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);

        bitmap.Render(map);

        return new Picture(bitmap);
    }

    private sealed class Picture
    {
        private readonly int _width;

        public Picture(BitmapSource bitmap)
        {
            _width = bitmap.PixelWidth;
            Pixels = new int[_width * bitmap.PixelHeight];
            bitmap.CopyPixels(Pixels, _width * 4, 0);
        }

        public int[] Pixels { get; }

        public Color this[int x, int y]
        {
            get
            {
                int pixel = Pixels[(y * _width) + x];

                return Color.FromRgb((byte)(pixel >> 16), (byte)(pixel >> 8), (byte)pixel);
            }
        }
    }
}
