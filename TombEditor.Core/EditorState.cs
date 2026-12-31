using System;
using System.Xml.Serialization;
using TombEditor.ExtensionHosting;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor
{
    public enum EditorMode
    {
        Geometry, Map2D, FaceEdit, Lighting, ObjectPlacement
    }

    public enum EditorToolType
    {
        None, Selection, Brush, Pencil,
        Fill, Group, GridPaint,
        Shovel, Smooth, Flatten,
        Drag, Ramp, QuarterPipe, HalfPipe, Bowl, Pyramid, Terrain, PortalDigger, /* Do not modify enum order after drag tool! */
        Line, Eraser, ObjectSelection, ObjectDeselection
    }

    public enum PaintGridSize
    {
        Grid2x2, Grid3x3, Grid4x4
    }

    public enum ObjectBrushShape
    {
        Circle, Square
    }

    public class EditorTool
    {
        public EditorToolType Tool { get; set; } = EditorToolType.Selection;
        public bool TextureUVFixer { get; set; } = true;
        public PaintGridSize GridSize { get; set; } = PaintGridSize.Grid2x2;

        /// <summary>
        /// Gets or sets the tool of an extension that takes the left button in the 3D view, or <see langword="null"/>. While there is one, <see cref="Tool"/> is <see cref="EditorToolType.Selection"/>, so
        /// nothing else takes the button for a tool of the editor.
        /// </summary>
        [XmlIgnore]
        public ExtensionTool? ExtensionTool { get; set; }

        public static bool operator ==(EditorTool first, EditorTool second)
        {
            return first.Tool == second.Tool && first.TextureUVFixer == second.TextureUVFixer && first.ExtensionTool == second.ExtensionTool;
        }

        public static bool operator !=(EditorTool first, EditorTool second)
        {
            return !(first == second);
        }

        public override bool Equals(object? obj)
        {
            if (!(obj is EditorTool))
                return false;
            return this == (EditorTool)obj;
        }

        public override int GetHashCode()
        {
            return Tool.GetHashCode() ^ (TextureUVFixer.GetHashCode() * 1334740973);
        }
    }

    /// <summary>
    /// The sectors that are selected in the selected room: the anchor and the dragged corner of the selection (<see cref="Start"/>, <see cref="End"/>), the arrow that the edits use, and the
    /// selected sectors themselves (<see cref="Region"/>), which can be any shape.
    /// </summary>
    /// <remarks>
    /// A plain selection is the rectangle between <see cref="Start"/> and <see cref="End"/>. A selection of another shape is made by setting <see cref="Region"/>; it keeps
    /// <see cref="Start"/> and <see cref="End"/> on the corners of its bounds, and setting either corner afterwards makes the selection the rectangle between the corners again.
    /// </remarks>
    public struct SectorSelection : IEquatable<SectorSelection>
    {
        private VectorInt2 _start;
        private VectorInt2 _end;

        // The selected sectors when they are not the whole rectangle between the corners; null for that rectangle.
        private SectorRegion? _mask;

        public static readonly SectorSelection None = new SectorSelection { Start = new VectorInt2(-1, -1), End = new VectorInt2(-1, -1) };

        /// <summary>Gets or sets the sector where the selection started. Setting it makes the selection the rectangle between <see cref="Start"/> and <see cref="End"/>.</summary>
        public VectorInt2 Start
        {
            readonly get => _start;
            set
            {
                _start = value;
                _mask = null;
            }
        }

        /// <summary>Gets or sets the sector where the selection ends. Setting it makes the selection the rectangle between <see cref="Start"/> and <see cref="End"/>.</summary>
        public VectorInt2 End
        {
            readonly get => _end;
            set
            {
                _end = value;
                _mask = null;
            }
        }

        public ArrowType Arrow { get; set; }

        /// <summary>
        /// Gets or sets the selected sectors, each whole or as one diagonal half. Setting it puts <see cref="Start"/> and <see cref="End"/> on the lowest and the highest corner of its bounds; setting an empty region
        /// puts them on the corners of <see cref="None"/>.
        /// </summary>
        public SectorRegion Region
        {
            readonly get => _mask ?? new SectorRegion(RectangleBetweenCorners);
            set
            {
                if (value.IsEmpty)
                {
                    _start = None._start;
                    _end = None._end;
                    _mask = null;
                    return;
                }

                _start = value.Bounds.Start;
                _end = value.Bounds.End;
                _mask = value.IsWholeRectangle && !value.HasHalves ? null : value;
            }
        }

        /// <summary>
        /// Gets the smallest rectangle around the selected sectors; both corners are inclusive. It is (-1, -1, -1, -1) when nothing is selected. Code that edits the sectors reads
        /// <see cref="Region"/>; the bounds are for what is a box by nature, such as a crop or a new room.
        /// </summary>
        public readonly RectangleInt2 Bounds => _mask?.Bounds ?? RectangleBetweenCorners;

        private readonly RectangleInt2 RectangleBetweenCorners => new RectangleInt2(VectorInt2.Min(_start, _end), VectorInt2.Max(_start, _end));

        public static bool operator ==(SectorSelection first, SectorSelection second) => first.Equals(second);

        public static bool operator !=(SectorSelection first, SectorSelection second) => !first.Equals(second);

        public readonly bool Equals(SectorSelection other)
            => _start == other._start && _end == other._end && Arrow == other.Arrow && Nullable.Equals(_mask, other._mask);

        public override readonly bool Equals(object? obj) => obj is SectorSelection other && Equals(other);

        public override readonly int GetHashCode()
        {
            int hash = Start.GetHashCode() ^ (End.GetHashCode() * unchecked((int)3062904283)) ^ (Arrow.GetHashCode() * 1334740973);
            return _mask is { } mask ? hash ^ mask.GetHashCode() : hash;
        }

        public readonly VectorInt2 Size => End - Start;
        public readonly bool Empty => this == None;
        public readonly bool Single => Size == VectorInt2.Zero;
        public readonly bool Valid => Start.X != -1 && Start.Y != -1 && End.X != -1 && End.Y != -1;
        public readonly bool ValidOrNone => Valid || this == None;

        public readonly SectorSelection ChangeArrows(ArrowType Arrow)
        {
            SectorSelection result = this;
            result.Arrow = Arrow;
            return result;
        }

        /// <summary>
        /// Clamps the selection to the sectors of a room, leaving out its border walls on the sides that a direction names.
        /// </summary>
        /// <param name="r">The room.</param>
        /// <param name="excludeBorderWallsDirection">The direction whose border walls are left out, <see cref="Direction.None"/> for the walls of no side, or <see langword="null"/> for every side.</param>
        /// <returns>The clamped selection, or <see langword="null"/> when nothing of it is left.</returns>
        public readonly SectorSelection? ClampToRoom(Room r, Direction? excludeBorderWallsDirection = Direction.None)
        {
            int[] c = new int[2] { 0, 0 }; // How many sectors to cut from compared area zone perimeter

            if (excludeBorderWallsDirection is null or Direction.NegativeX or Direction.PositiveX)
            {
                if ((Start.Y == 0 || Start.Y == r.NumZSectors - 1) && Bounds.Size.Y == 0)
                    return null;
                c[0] = 1;
            }

            if (excludeBorderWallsDirection is null or Direction.NegativeZ or Direction.PositiveZ)
            {
                if ((Start.X == 0 || Start.X == r.NumXSectors - 1) && Bounds.Size.X == 0)
                    return null;
                c[1] = 1;
            }

            var clamped = new SectorSelection()
            {
                Start = new VectorInt2(MathC.Clamp(Start.X, c[1], r.NumXSectors - (1 + c[1])), MathC.Clamp(Start.Y, c[0], r.NumZSectors - (1 + c[0]))),
                End = new VectorInt2(MathC.Clamp(End.X, c[1], r.NumXSectors - (1 + c[1])), MathC.Clamp(End.Y, c[0], r.NumZSectors - (1 + c[0])))
            };

            if (_mask is not { } mask)
                return clamped;

            SectorRegion inside = mask.Intersect(clamped.Bounds);
            return inside.IsEmpty ? null : new SectorSelection { Region = inside };
        }
    }

    public struct TextureSelection
    {
        public int Index { get; set; }
        public int Triangle { get; set; }
        public bool Invisible { get; set; }
        public bool DoubleSided { get; set; }
        public bool Transparent { get; set; }

        public static readonly TextureSelection None = new TextureSelection { Index = -1 };

        public static bool operator ==(TextureSelection first, TextureSelection second)
        {
            return first.Index == second.Index && first.Triangle == second.Triangle &&
                first.Invisible == second.Invisible && first.DoubleSided == second.DoubleSided && first.Transparent == second.Transparent;
        }

        public static bool operator !=(TextureSelection first, TextureSelection second)
        {
            return first.Index != second.Index || first.Triangle != second.Triangle ||
                first.Invisible != second.Invisible || first.DoubleSided != second.DoubleSided || first.Transparent != second.Transparent;
        }

        public override bool Equals(object? obj)
        {
            if (!(obj is TextureSelection))
                return false;
            return this == (TextureSelection)obj;
        }

        public override int GetHashCode()
        {
            return Index.GetHashCode() ^ (Triangle.GetHashCode() * unchecked((int)3062904283)) ^
                (Invisible ? 0x5d5edef6 : 0) ^ (DoubleSided ? 0x07b4bc1e : 0) ^ (Transparent ? 0x1d5ff7db : 0);
        }
    }
}
