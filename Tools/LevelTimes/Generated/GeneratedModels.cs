using System.Globalization;
using System.Numerics;
using System.Text;
using TestSupport;
using TombLib.LevelData;

namespace LevelTimes.Generated;

/// <summary>Writes two imported models, each a wavy ground of 20,000 triangles with its own picture, and places them in two rooms.</summary>
internal static class GeneratedModels
{
    private const int CellsPerSide = 100;
    private const float CellSize = 60.0f;

    /// <summary>Writes the models, adds them to the level and places each one.</summary>
    public static void Add(LevelSettings settings, string folder, List<RoomBuilder> rooms)
    {
        string models = Path.Combine(folder, "Models");
        Directory.CreateDirectory(models);

        for (int i = 0; i < 2; i++)
        {
            string path = Path.Combine(models, $"ground{i}.obj");
            var geometry = new ImportedGeometry();
            ImportedGeometryInfo info = ImportedGeometryInfo.Default;

            WriteModel(models, $"ground{i}", path, phase: i);
            info.Name = $"Ground {i}";
            info.Path = settings.MakeRelative(path, VariableType.LevelDirectory);
            info.MappedUV = true;

            settings.ImportedGeometries.Add(geometry);
            settings.ImportedGeometryUpdate(geometry, info);

            if (geometry.LoadedModel is null)
                throw new InvalidOperationException("The generated model did not load.", geometry.LoadException);

            rooms[3 + i].Add(new ImportedGeometryInstance { Model = geometry, Position = new Vector3(2.0f, 0.25f, 2.0f) * Level.SectorSizeUnit });
        }
    }

    private static void WriteModel(string folder, string name, string path, int phase)
    {
        var text = new StringBuilder();

        TexturePictures.ColoredTiles(512, 512, 64, seed: 300 + phase).SaveToFile(Path.Combine(folder, name + ".png"));
        File.WriteAllText(Path.Combine(folder, name + ".mtl"), $"newmtl {name}\nmap_Kd {name}.png\n");
        text.Append(CultureInfo.InvariantCulture, $"mtllib {name}.mtl\no {name}\nusemtl {name}\n");

        for (int x = 0; x <= CellsPerSide; x++)
        {
            for (int z = 0; z <= CellsPerSide; z++)
            {
                double height = 80.0 * Math.Sin(x * 0.2 + phase) * Math.Cos(z * 0.15);

                text.Append(CultureInfo.InvariantCulture, $"v {x * CellSize:F2} {height:F3} {z * CellSize:F2}\nvt {x / (double)CellsPerSide:F4} {z / (double)CellsPerSide:F4}\n");
            }
        }

        for (int x = 0; x < CellsPerSide; x++)
        {
            for (int z = 0; z < CellsPerSide; z++)
            {
                int first = 1 + x * (CellsPerSide + 1) + z;
                int second = first + CellsPerSide + 1;

                text.Append(CultureInfo.InvariantCulture, $"f {first}/{first} {first + 1}/{first + 1} {second + 1}/{second + 1}\nf {first}/{first} {second + 1}/{second + 1} {second}/{second}\n");
            }
        }

        File.WriteAllText(path, text.ToString());
    }
}
