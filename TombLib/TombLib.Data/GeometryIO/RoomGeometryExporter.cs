using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.GeometryIO
{
    sealed public class RoomExportResult
    {
        public List<string> Errors { get; set; } = new List<string>();
        public List<string> Warnings { get; set; } = new List<string>();
        public IOModel Model { get; set; }

        public bool Valid()
        {
            if (Model.Materials.Count == 0 || Model.Meshes.Count == 0)
                return false;

            int vertexCount = 0;
            foreach (var mesh in Model.Meshes)
                vertexCount += mesh.Indices.Count;

            return vertexCount > 0;
        }
    }

    public class SplitPageReference
    {
        public int Index { get; }
        public string Path { get; }

        private int _startX;
        private int _startY;
        private int _width;
        private int _height;
        private Texture _texture;

        public SplitPageReference(Texture texture, int index, int x, int y, string path)
        {
            var splitSize = RoomGeometryExporter.SplitPageSize;

            Index = index;
            Path = path;
            _startX = x * splitSize;
            _startY = y * splitSize;
            _width = (x * splitSize + splitSize > texture.Image.Width ? texture.Image.Width - x * splitSize : splitSize);
            _height = (y * splitSize + splitSize > texture.Image.Height ? texture.Image.Height - y * splitSize : splitSize);
            _texture = texture;
        }

        public void SaveTexture()
        {
            ImageC newImage = ImageC.CreateNew(RoomGeometryExporter.SplitPageSize, RoomGeometryExporter.SplitPageSize);
            newImage.CopyFrom(0, 0, _texture.Image, _startX, _startY, _width, _height);
            newImage.SaveToFile(Path);
        }
    }

    public static class RoomGeometryExporter
    {
        public const string RoomIdentifier = "TeRoom_";
        public const int SplitPageSize = 256;

        private static Vector2 GetNormalizedPageUVs(Vector2 uv, int textureWidth, int textureHeight, int page)
        {
            int numXPages = getNumXPages(textureWidth);
            int numYPages = getNumYPages(textureHeight);
            int yPage = page / numXPages;
            int xPage = page % numXPages;
            int uOffset = xPage * SplitPageSize;
            int vOffset = yPage * SplitPageSize;
            return new Vector2((uv.X - uOffset) / SplitPageSize, (uv.Y - vOffset) / SplitPageSize);
        }

        private static int getNumXPages(int width)
        {
            return (int)Math.Ceiling((float)width / SplitPageSize);
        }

        private static int getNumYPages(int height)
        {
            return (int)Math.Ceiling((float)height / SplitPageSize);
        }

        public static RoomExportResult ExportRooms(IEnumerable<Room> roomsToExport, string filePath, Level level, bool exportInWorldCoordinates = false)
        {
            RoomExportResult result = new RoomExportResult();
            try
            {
                //Prepare data for export
                var model = new IOModel();
                var usedTextures = new List<Texture>();
                var splitPages = new List<SplitPageReference>();

                foreach (var room in roomsToExport)
                {
                    for (int x = 0; x < room.NumXSectors; x++)
                    {
                        for (int z = 0; z < room.NumZSectors; z++)
                        {
                            var sector = room.GetSector(new VectorInt2(x, z));
                            foreach (SectorFace face in sector.GetFaceTextures().Keys)
                            {
                                var faceTexture = sector.GetFaceTexture(face);
                                if (faceTexture.TextureIsInvisible || faceTexture.TextureIsUnavailable || faceTexture.Texture == null)
                                    continue;
                                if (!usedTextures.Contains(faceTexture.Texture))
                                    usedTextures.Add(faceTexture.Texture);
                            }

                            foreach (TextureArea texture in sector.Looks.AddedFaces.SelectMany(group => group.Textures))
                            {
                                if (!texture.TextureIsInvisible && !texture.TextureIsUnavailable && !usedTextures.Contains(texture.Texture))
                                    usedTextures.Add(texture.Texture);
                            }
                        }
                    }
                }

                for (int j = 0; j < usedTextures.Count; j++)
                {
                    var tex = usedTextures[j];
                    int numXPages = getNumXPages(tex.Image.Width);
                    int numYPages = getNumYPages(tex.Image.Height);
                    string baseName = Path.GetFileNameWithoutExtension(tex.Image.FileName);

                    for (int y = 0; y < numYPages; y++)
                    {
                        for (int x  = 0; x < numXPages; x++)
                        {
                            // Generate future page reference but postpone actual file creation until model is made.
                            string textureFileName = baseName + "_" + x + "_" + y + ".png";
                            var page = new SplitPageReference(tex, y * numXPages + x, x, y, Path.Combine(Path.GetDirectoryName(filePath), textureFileName));
                            splitPages.Add(page);

                            var matOpaque = new IOMaterial(Material.Material_Opaque + "_" + j + "_" + page.Index, tex, page.Path, false, false, 0, page.Index);
                            var matOpaqueDoubleSided = new IOMaterial(Material.Material_OpaqueDoubleSided + "_" + j + "_" + page.Index, tex, page.Path, false, true, 0, page.Index);
                            var matAdditiveBlending = new IOMaterial(Material.Material_AdditiveBlending + "_" + j + "_" + page.Index, tex, page.Path, true, false, 0, page.Index);
                            var matAdditiveBlendingDoubleSided = new IOMaterial(Material.Material_AdditiveBlendingDoubleSided + "_" + j + "_" + page.Index, tex, page.Path, true, true, 0, page.Index);

                            model.Materials.Add(matOpaque);
                            model.Materials.Add(matOpaqueDoubleSided);
                            model.Materials.Add(matAdditiveBlending);
                            model.Materials.Add(matAdditiveBlendingDoubleSided);
                        }
                    }
                }

                foreach (var room in roomsToExport)
                {
                    RoomFaces faces = room.Drawn;
                    Vector3 offset;
                    if (exportInWorldCoordinates)
                        // If we're in multi-room export, use world position
                        offset = room.WorldPos;
                    else
                    {
                        // Make room center pivot if we're in single-room export mode
                        offset = -room.GetLocalCenter();
                        int x = (int)-offset.X / (int)Level.SectorSizeUnit;
                        int z = (int)-offset.Z / (int)Level.SectorSizeUnit;
                        offset.Y = -room.GetLowestCorner(new RectangleInt2(x, z, x, z));
                    }

                    int index = level.Rooms.ReferenceIndexOf(room);
                    int xOff = room.Position.X;
                    int yOff = room.Position.Y;
                    int zOff = room.Position.Z;

                    // Append the Offset to the Mesh name, we can later calculate the correct position
                    string meshFormat = "TeRoom_{0}_{1}_{2}_{3}";
                    var mesh = new IOMesh(string.Format(meshFormat, index, xOff, yOff, zOff));

                    for (int x = 0; x < room.NumXSectors; x++)
                    for (int z = 0; z < room.NumZSectors; z++)
                    {
                        var sector = room.GetSector(new VectorInt2(x, z));

                        foreach (SectorFace face in sector.GetFaceTextures().Keys)
                        {
                            var faceTexture = sector.GetFaceTexture(face);

                            if (faceTexture.TextureIsInvisible || faceTexture.TextureIsUnavailable)
                                continue;

                            var id = new FaceId(x, z, face);

                            if (!faces.TryGet(id, out RoomFace drawn) || room.Added?.Covers(id) == true)
                                continue;

                            TextureArea textureArea = faces.TextureOf(drawn);

                            if (textureArea.TextureIsUnavailable || textureArea.TextureIsInvisible)
                                continue;

                            AddPolygon(new VectorInt2(x, z), GetPolygonShape(drawn.Shape), textureArea, faces.CornerCount(drawn), number =>
                            {
                                int vertex = faces.Corner(drawn, number);
                                return (faces.Positions[vertex], faces.TextureCoordinates[vertex], faces.Colors[vertex]);
                            });
                        }
                    }

                    // The faces that extensions added are no part of the sectors, but the game draws them too.
                    if (room.Added is { } added)
                    {
                        foreach (AddedRoomFace face in added.Faces)
                        {
                            TextureArea textureArea = added.TextureOf(face);

                            if (!textureArea.TextureIsUnavailable && !textureArea.TextureIsInvisible)
                            {
                                AddPolygon(face.Sector, face.CornerCount == 3 ? IOPolygonShape.Triangle : IOPolygonShape.Quad, textureArea, face.CornerCount,
                                    number => (added.Corners[face.FirstCorner + number].Position, textureArea.GetTexCoord(number), added.Colors[face.FirstCorner + number]));
                            }
                        }
                    }

                    void AddPolygon(VectorInt2 sector, IOPolygonShape shape, TextureArea textureArea, int cornerCount, Func<int, (Vector3 Position, Vector2 TextureCoordinate, Vector3 Color)> cornerOf)
                    {
                        int textureAreaPage = GetTextureAreaPage(textureArea, out bool crossesPageBorder);
                        if (crossesPageBorder)
                            result.Warnings.Add(GetPageBorderWarning(room, sector.X, sector.Y));

                        int textureWidth = textureArea.Texture.Image.Width;
                        int textureHeight = textureArea.Texture.Image.Height;
                        var poly = new IOPolygon(shape);

                        for (int number = 0; number < cornerCount; number++)
                        {
                            var (position, textureCoordinate, color) = cornerOf(number);

                            poly.Indices.Add(mesh.Positions.Count);
                            mesh.Positions.Add(position + offset);
                            mesh.UV.Add(GetNormalizedPageUVs(textureCoordinate, textureWidth, textureHeight, textureAreaPage));
                            mesh.Colors.Add(new Vector4(color, 1.0f));
                        }

                        var mat = model.GetMaterial(textureArea.Texture,
                                                    textureArea.BlendMode >= BlendMode.Additive,
                                                    textureAreaPage,
                                                    textureArea.DoubleSided,
                                                    0);

                        if (!mesh.Submeshes.ContainsKey(mat))
                            mesh.Submeshes.Add(mat, new IOSubmesh(mat));

                        mesh.Submeshes[mat].Polygons.Add(poly);
                    }
                    model.Meshes.Add(mesh);
                }

                // Save only texture pages which are actually used in model.
                foreach (var page in splitPages)
                    if (model.UsedMaterials.Any(mat => mat.Path == page.Path))
                        page.SaveTexture();

                result.Model = model;

                if (!result.Valid())
                    result.Errors.Add("Nothing was exported. Check if rooms selected for export are textured and has any geometry.");
            }
            catch (Exception e)
            {
                result.Errors.Add(e.Message);
            }
            return result;
        }

        private static IOPolygonShape GetPolygonShape(FaceShape shape) => shape switch
        {
            FaceShape.Triangle => IOPolygonShape.Triangle,
            FaceShape.Quad => IOPolygonShape.Quad,
            _ => throw new NotSupportedException($"A face with the shape {shape} cannot be exported.")
        };

        private static string GetPageBorderWarning(Room room, int x, int z)
        {
            return string.Format("The face at ({0},{1}) in room {2} has a texture that crosses the border of a page of {3} pixels. The exported face does not show all of it.", x, z, room, SplitPageSize);
        }

        // An area that crosses the border of a page belongs to the page of its upper left corner, or to the nearest one if that corner is outside of the picture.
        private static int GetTextureAreaPage(TextureArea textureArea, out bool crossesPageBorder)
        {
            int width = textureArea.Texture.Image.Width;
            int height = textureArea.Texture.Image.Height;
            int numXPages = (int)Math.Ceiling((float)width / SplitPageSize);
            int numYPages = (int)Math.Ceiling((float)height / SplitPageSize);

            Rectangle2 textureRect = textureArea.GetRect();

            for (int yPage = 0; yPage < numYPages; yPage++)
                for (int xPage = 0; xPage < numXPages; xPage++)
                {
                    Rectangle2 pageRect = new RectangleInt2(xPage * SplitPageSize, yPage * SplitPageSize, (xPage + 1) * SplitPageSize, (yPage + 1) * SplitPageSize);
                    if(pageRect.Contains(textureRect))
                    {
                        crossesPageBorder = false;
                        return yPage * numXPages + xPage;
                    }
                }

            crossesPageBorder = true;

            int cornerX = Math.Clamp((int)(textureRect.Start.X / SplitPageSize), 0, numXPages - 1);
            int cornerY = Math.Clamp((int)(textureRect.Start.Y / SplitPageSize), 0, numYPages - 1);
            return cornerY * numXPages + cornerX;
        }
    }
}
