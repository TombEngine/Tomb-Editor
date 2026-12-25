#nullable enable

using System.Numerics;
using System.Text;
using TestSupport;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using static TestSupport.Invariant;

namespace TombLib.Data.Tests.GeometryIO;

/// <summary>The model that rooms are exported as, and the pictures that are written beside it.</summary>
[TestClass]
public sealed class RoomGeometryExporterTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Data.Tests", "GeometryIO", "Goldens");

    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("RoomExport-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void RoomsAreExportedAsTheGoldenSays(bool inWorldCoordinates)
    {
        Level level = CreateLevel();
        RoomExportResult result = Export(level, inWorldCoordinates);

        Assert.AreEqual(string.Empty, string.Join('\n', result.Errors));

        Golden.Verify(s_goldenFolder, "RoomExport" + (inWorldCoordinates ? ".World" : ".Rooms"), Describe(result));
    }

    private static Level CreateLevel()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 5, 5, new VectorInt3(3, 512, 7));
        RoomBuilder annex = builder.AddRoom("Annex", 3, 3, new VectorInt3(12, 0, 2));

        hall.Floor(new RectangleInt2(1, 1, 1, 1), 512);
        hall.FloorCorners(3, 3, 256, 512, 256, 0);
        hall.CeilingCorners(2, 2, 2048, 2304, 2048, 2048);
        hall.DiagonalWall(3, 1, DiagonalSplit.XnZp);

        Level level = builder.Build();
        var small = new PlainTexture(level.Settings, "stone.png", 128, 256);
        var large = new PlainTexture(level.Settings, "wood.png", 512, 300);

        for (int x = 0; x < hall.Room.NumXSectors; x++)
        {
            for (int z = 0; z < hall.Room.NumZSectors; z++)
            {
                foreach (SectorFace face in Enum.GetValues<SectorFace>())
                {
                    int pick = (x * 7 + z * 3 + (int)face) % 5;

                    hall.Room.Sectors[x, z].SetFaceTexture(face, pick switch
                    {
                        0 => Area(small, 0, 0),
                        1 => Area(small, 64, 128) with { BlendMode = BlendMode.Additive },
                        2 => Area(large, 256, 64) with { DoubleSided = true },
                        3 => Area(large, 128, 192),
                        _ => TextureArea.Invisible
                    });
                }
            }
        }

        annex.Room.Sectors[1, 1].SetFaceTexture(SectorFace.Floor, Area(small, 0, 64));
        annex.Room.Sectors[1, 1].SetFaceTexture(SectorFace.Ceiling, Area(large, 448, 0) with { BlendMode = BlendMode.Additive, DoubleSided = true });

        builder.Build();

        // A color of its own for each vertex, so that the golden shows which one goes where.
        foreach (Room room in level.ExistingRooms)
        {
            for (int i = 0; i < room.RoomGeometry.VertexColors.Count; i++)
                room.RoomGeometry.VertexColors[i] = new Vector3(i / 100, i / 10 % 10, i % 10) / 10.0f;
        }

        return level;
    }

    private RoomExportResult Export(Level level, bool inWorldCoordinates = false)
        => RoomGeometryExporter.ExportRooms(level.ExistingRooms, Path.Combine(_folder, "rooms.obj"), level, inWorldCoordinates);

    private static TextureArea Area(Texture texture, float x, float y)
        => new()
        {
            Texture = texture,
            TexCoord0 = new Vector2(x, y),
            TexCoord1 = new Vector2(x + 64.0f, y),
            TexCoord2 = new Vector2(x + 64.0f, y + 64.0f),
            TexCoord3 = new Vector2(x, y + 64.0f)
        };

    private string Describe(RoomExportResult result)
    {
        var text = new StringBuilder();

        foreach (string message in result.Warnings)
            Line(message);

        foreach (IOMaterial material in result.Model.Materials)
        {
            Line($"material {material.Name} page={I(material.Page)} file={Path.GetFileName(material.Path)} additive={material.AdditiveBlending} doubleSided={material.DoubleSided} " +
                $"used={result.Model.UsedMaterials.Contains(material)}");
        }

        foreach (IOMesh mesh in result.Model.Meshes)
        {
            Line("mesh " + mesh.Name);

            foreach (IOSubmesh submesh in mesh.Submeshes.Values)
            {
                foreach (IOPolygon polygon in submesh.Polygons)
                    Line($"  {submesh.Material.Name} {polygon.Shape} {string.Join(' ', polygon.Indices.Select(index => $"{I(index)}:{V(mesh.Positions[index], 1)}{V(mesh.UV[index])}{V(mesh.Colors[index].To3(), 1)}"))}");
            }
        }

        foreach (string file in Directory.GetFiles(_folder).Order(StringComparer.Ordinal))
        {
            ImageC picture = ImageC.FromFile(file);
            Line($"picture {Path.GetFileName(file)} {I(picture.Width)}x{I(picture.Height)} {TextChecksum.Of(picture.ToByteArray())}");
        }

        return text.ToString();

        void Line(string line)
            => text.Append(line).Append('\n');
    }

    /// <summary>A texture with a picture that is in no file.</summary>
    private sealed class PlainTexture : LevelTexture
    {
        public PlainTexture(LevelSettings settings, string name, int width, int height)
            : base(settings, name)
        {
            ImageC image = WadFixture.GradientTexture(width, height).Image;
            image.FileName = name;
            Image = image;
            LoadException = null;
        }
    }
}
