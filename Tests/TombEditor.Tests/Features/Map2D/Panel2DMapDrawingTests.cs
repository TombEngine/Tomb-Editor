using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DarkUI.WPF;
using TestSupport;
using TombEditor.Features.Map2D;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Features.Map2D;

/// <summary>
/// The lines of the 2D map are whole pixels with closed corners at any zoom and scale of the screen, and the depth bar has the same readable colors in every theme.
/// </summary>
[TestClass]
[DoNotParallelize]
public class Panel2DMapDrawingTests
{
    private const int Width = 480;
    private const int Height = 400;

    private static readonly Color s_grid = Colors.LightGray;

    [TestMethod]
    [DataRow(1.0, 4.3f)]
    [DataRow(1.25, 4.3f)]
    [DataRow(1.5, 4.3f)]
    [DataRow(1.0, 11.7f)]
    [DataRow(1.25, 11.7f)]
    [DataRow(1.5, 11.7f)]
    public void OutlinesAndGridLines_AreWholePixelsWithClosedCorners(double scale, float zoom)
        => WithMap((map, room) =>
        {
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
            Assert.IsTrue(colors.Contains(s_grid), "The grid is there.");
            Assert.AreEqual(5, colors.Count, string.Join(", ", colors));

            foreach ((int x, int y) in new[] { (left, top), (right, top), (left, bottom), (right, bottom) })
                Assert.AreEqual(Colors.Black, picture[x, y], $"The corner {x},{y} is closed.");

            Assert.AreEqual(inner.Width * scale, right - left, 1.0);
            Assert.AreEqual(inner.Height * scale, bottom - top, 1.0);
        });

    [TestMethod]
    public void TheDepthBar_HasTheSameReadableColorsInEveryTheme()
        => WithMap((map, _) =>
        {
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

            // The face of the bar is light, with marks that are darker, and the numbers beside it are dark on the white sheet.
            int[] face = [.. Enumerable.Range(40, Height - 80).Select(y => (int)first[Width - 28, y].G)];

            Assert.IsTrue(face.Max() > 170, $"The face is {face.Max()}.");
            Assert.IsTrue(face.Max() - face.Min() > 10, $"The marks are {face.Min()} on {face.Max()}.");

            int darkest = (from y in Enumerable.Range(45, Height - 90) from x in Enumerable.Range(Width - 80, 24) select (int)first[x, y].G).Min();

            Assert.IsTrue(darkest < 130, $"The darkest pixel of the numbers is {darkest}.");
        });

    [TestMethod]
    public void TwoPortalRooms_HaveDotsOfWholePixelsBetweenThem()
        => WithMap((map, room) =>
        {
            Level level = Editor.Instance.Level;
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

    private static void WithMap(Action<Panel2DMap, Room> body)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            Editor editor = rig.Editor;
            var room = new Room(editor.Level, 10, 8, Vector3.One) { Position = new VectorInt3(43, 0, 44) };

            Array.Clear(editor.Level.Rooms);
            editor.Level.Rooms[0] = room;

            // A pillar, a wall at the edge and one in a corner.
            foreach ((int x, int z) in new[] { (4, 3), (1, 5), (6, 6) })
                room.Sectors[x, z].Type = SectorType.Wall;

            editor.SelectRoom(room);

            using var map = new Panel2DMap { Width = Width, Height = Height };

            // The map takes the size of the world and the range of the depth bar from this event.
            editor.GameVersionChange();
            body(map, room);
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
