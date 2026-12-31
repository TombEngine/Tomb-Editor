using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using TombLib.GeometryIO;
using TombLib.IO;
using TombLib.Utils;
using System.Linq;
using TombLib.Graphics;

namespace TombLib.Wad
{
    public struct VertexAttributes
    {
        public int Glow;
        public int Move;
    }

    public struct VertexWeight
    {
        public int[] Index;
        public float[] Weight;

        public VertexWeight()
        {
            Index = new int[4];
            Weight = new float[4];
        }

        public bool Valid()
        {
            return Weight[0] > 0.0f || Weight[1] > 0.0f ||
                   Weight[2] > 0.0f || Weight[3] > 0.0f;
        }

        public static bool operator ==(VertexWeight a, VertexWeight b)
        {
            for (int i = 0; i < 4; i++)
            {
                if (a.Index[i] != b.Index[i] || a.Weight[i] != b.Weight[i])
                    return false;
            }
            return true;
        }

        public static bool operator !=(VertexWeight a, VertexWeight b)
        {
            return !(a == b);
        }

        public override bool Equals(object obj)
        {
            return obj is VertexWeight other && this == other;
        }

        public override int GetHashCode()
        {
            int hash = 17;
            for (int i = 0; i < 4; i++)
            {
                hash = hash * 23 + Index[i];
                hash = hash * 23 + Weight[i].GetHashCode();
            }
            return hash;
        }

        public override string ToString()
        {
            var epsilon = 0.001f;
            return (Weight[0] > epsilon ? (Index[0].ToString() + ": " + Weight[0].ToString() + "\n") : string.Empty) +
                   (Weight[1] > epsilon ? (Index[1].ToString() + ": " + Weight[1].ToString() + "\n") : string.Empty) +
                   (Weight[2] > epsilon ? (Index[2].ToString() + ": " + Weight[2].ToString() + "\n") : string.Empty) +
                   (Weight[3] > epsilon ? (Index[3].ToString() + ": " + Weight[3].ToString() + "\n") : string.Empty);
        }
    }

    public class WadMesh : ICloneable
    {
        public string Name { get; set; }
        public List<Vector3> VertexPositions { get; set; } = new List<Vector3>();
        public List<Vector3> VertexNormals { get; set; } = new List<Vector3>();
        public List<Vector3> VertexColors { get; set; } = new List<Vector3>();
        public List<VertexWeight> VertexWeights { get; set; } = new List<VertexWeight>();
        public List<VertexAttributes> VertexAttributes { get; set; } = new List<VertexAttributes>();
        public List<WadPolygon> Polys { get; set; } = new List<WadPolygon>();
        public BoundingSphere BoundingSphere { get; set; }
        public BoundingBox BoundingBox { get; set; }
        public WadMeshLightingType LightingType { get; set; }
        public bool Hidden { get; set; }

        public Hash Hash => Hash.FromByteArray(ToByteArray());

        public bool HasColors  => VertexColors.Count == VertexPositions.Count;
        public bool HasNormals => VertexNormals.Count == VertexPositions.Count;
        public bool HasAttributes => VertexAttributes.Count == VertexPositions.Count;
        public bool HasWeights => VertexWeights.Count == VertexPositions.Count;

#nullable enable

        // The canonical areas in the order of the polygons, without duplicates. The order matters: the first area of
        // Wad2.MeshTexInfosUnique is the placeholder texture of the mesh imports. It is collected sequentially because it is
        // called for every mesh of a wad on each change of the wad, and typical meshes are small.
        public List<TextureArea> TextureAreas => Polys.Select(p => p.Texture.GetCanonicalTexture(p.IsTriangle)).Distinct().ToList();

#nullable restore

        public static readonly TextureArea EmptyTextureArea = new TextureArea()
        {
            Texture = new WadTexture(Texture.UnloadedPlaceholder),
            TexCoord0 = Vector2.Zero,
            TexCoord1 = new Vector2(0, Texture.UnloadedPlaceholder.Height),
            TexCoord2 = new Vector2(Texture.UnloadedPlaceholder.Width, Texture.UnloadedPlaceholder.Height),
            TexCoord3 = new Vector2(Texture.UnloadedPlaceholder.Width, 0),
        };

        public WadMesh Clone()
        {
            var mesh = (WadMesh)MemberwiseClone();
            mesh.VertexPositions = new List<Vector3>(VertexPositions);
            mesh.VertexNormals = new List<Vector3>(VertexNormals);
            mesh.VertexColors = new List<Vector3>(VertexColors);
            mesh.VertexAttributes = new List<VertexAttributes>(VertexAttributes);
            mesh.VertexWeights = new List<VertexWeight>(VertexWeights);
            mesh.Polys = new List<WadPolygon>(Polys);
            return mesh;
        }
        object ICloneable.Clone() => Clone();

        /// <summary>Tells whether another mesh has the same content, down to the texture objects of its faces and the parts of them that the level gets.</summary>
        /// <param name="other">The other mesh.</param>
        /// <returns><see langword="true"/> when nothing differs.</returns>
        public bool HasSameContent(WadMesh other)
            => Name == other.Name && Hidden == other.Hidden && BoundingBox == other.BoundingBox && Hash == other.Hash
                && Polys.Zip(other.Polys).All(static pair =>
                    ReferenceEquals(pair.First.Texture.Texture, pair.Second.Texture.Texture) && pair.First.Texture.ParentArea == pair.Second.Texture.ParentArea);

        /// <summary>Takes over everything of another mesh, whose lists belong to this mesh from now on.</summary>
        /// <param name="content">The mesh, such as an earlier <see cref="Clone"/>, that nobody uses any more.</param>
        public void TakeContent(WadMesh content)
        {
            Name = content.Name;
            VertexPositions = content.VertexPositions;
            VertexNormals = content.VertexNormals;
            VertexColors = content.VertexColors;
            VertexWeights = content.VertexWeights;
            VertexAttributes = content.VertexAttributes;
            Polys = content.Polys;
            BoundingSphere = content.BoundingSphere;
            BoundingBox = content.BoundingBox;
            LightingType = content.LightingType;
            Hidden = content.Hidden;
        }

        public byte[] ToByteArray()
        {
            using (var ms = new MemoryStream())
            {
                var writer = new BinaryWriterEx(ms);
                writer.Write(BoundingSphere.Center.X);
                writer.Write(BoundingSphere.Center.Y);
                writer.Write(BoundingSphere.Center.Z);
                writer.Write(BoundingSphere.Radius);
                writer.Write((int)LightingType);

                int numVertices = VertexPositions.Count;
                writer.Write(numVertices);

                for (int i = 0; i < VertexPositions.Count; i++)
                    writer.Write(VertexPositions[i]);

                if (VertexNormals.Count > 0)
                    for (int i = 0; i < VertexNormals.Count; i++)
                        writer.Write(VertexNormals[i]);

                if (VertexColors.Count > 0)
                    for (int i = 0; i < VertexColors.Count; i++)
                        writer.Write(VertexColors[i]);

                if (VertexAttributes.Count > 0)
                    for (int i = 0; i < VertexAttributes.Count; i++)
                    {
                        writer.Write(VertexAttributes[i].Glow);
                        writer.Write(VertexAttributes[i].Move);
                    }

                if (VertexWeights.Count > 0)
                    for (int i = 0; i < VertexWeights.Count; i++)
                        for (int j = 0; j < VertexWeights[i].Index.Length; j++)
                        {
                            writer.Write(VertexWeights[i].Index[j]);
                            writer.Write(VertexWeights[i].Weight[j]);
                        }

                int numPolygons = Polys.Count;
                writer.Write(numPolygons);
                for (int i = 0; i < Polys.Count; i++)
                {
                    WadPolygon poly = Polys[i];
                    writer.Write((ushort)Polys[i].Shape);
                    writer.Write(Polys[i].Index0);
                    writer.Write(Polys[i].Index1);
                    writer.Write(Polys[i].Index2);
                    if (Polys[i].Shape == WadPolygonShape.Quad)
                        writer.Write(Polys[i].Index3);
                    writer.Write(((WadTexture)Polys[i].Texture.Texture).Hash);
                    writer.Write(Polys[i].Texture.DoubleSided);
                    writer.Write((short)Polys[i].Texture.BlendMode);
                    writer.Write(Polys[i].Texture.TexCoord0);
                    writer.Write(Polys[i].Texture.TexCoord1);
                    writer.Write(Polys[i].Texture.TexCoord2);
                    if (Polys[i].Shape == WadPolygonShape.Quad)
                        writer.Write(Polys[i].Texture.TexCoord3);
                    writer.Write(Polys[i].ShineStrength);
                }

                return ms.ToArray();
            }
        }

        /// <summary>Calculates the box around the mesh in the order of the games, with the top in the minimum.</summary>
        /// <param name="transform">What is done to the mesh before.</param>
        /// <returns>The box, which is empty for a mesh without vertices.</returns>
        public BoundingBox CalculateBoundingBox(Matrix4x4 transform)
        {
            if (VertexPositions.Count == 0)
                return default;

            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float minZ = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;
            float maxZ = float.MinValue;
            
            foreach (Vector3 oldVertex in VertexPositions)
            {
                var transformedVertex = MathC.HomogenousTransform(oldVertex, transform);

                minX = (float)Math.Min(transformedVertex.X, minX);
                minY = (float)Math.Min(transformedVertex.Y, minY);
                minZ = (float)Math.Min(transformedVertex.Z, minZ);
                maxX = (float)Math.Max(transformedVertex.X, maxX);
                maxY = (float)Math.Max(transformedVertex.Y, maxY);
                maxZ = (float)Math.Max(transformedVertex.Z, maxZ);
            }

            return new BoundingBox(new Vector3(minX, maxY, minZ), new Vector3(maxX, minY, maxZ));
        }

        public BoundingBox CalculateBoundingBox()
        {
            Vector3 min = new Vector3(float.MaxValue);
            Vector3 max = new Vector3(float.MinValue);
            foreach (Vector3 oldVertex in VertexPositions)
            {
                min = Vector3.Min(oldVertex, min);
                max = Vector3.Max(oldVertex, max);
            }
            return new BoundingBox(min, max);
        }

        public BoundingSphere CalculateBoundingSphere()
        {
            // Gets midpoint between circumscribed and inscribed spheres, since
            // this seems to be optimal radius for most meshes.

            return BoundingSphere.FromBoundingBox(CalculateBoundingBox());
        }

        public void CalculateNormals(bool weighted = true)
        {
            var helper = new VertexNormalAverageHelper(VertexPositions);

            foreach (var poly in Polys)
            {
                if (poly.IsTriangle)
                    helper.AddPolygon(weighted, poly.Index0, poly.Index1, poly.Index2);
                else
                    helper.AddPolygon(weighted, poly.Index0, poly.Index1, poly.Index2, poly.Index3);
            }

            VertexNormals = helper.CalculateNormals();
        }

        public bool GenerateMissingVertexData()
        {
            bool result = false;

            if (!HasColors)
            {
                result = true;
                VertexColors = Enumerable.Repeat(Vector3.One, VertexPositions.Count).ToList();
            }

            if (!HasAttributes)
            {
                result = true;
                VertexAttributes = Enumerable.Repeat(new VertexAttributes(), VertexPositions.Count).ToList();
            }

            if (!HasWeights)
            {
                result = true;
                VertexWeights = Enumerable.Repeat(new VertexWeight(), VertexPositions.Count).ToList();
            }

            return result;
        }

        private class TexturePackingResult
        {
            public List<WadMesh> Meshes { get; } = new List<WadMesh>();
            public Dictionary<Hash, WadTexture.AtlasReference> TextureReferences { get; } = new Dictionary<Hash, WadTexture.AtlasReference>();
            public List<WadTexture> Pages { get; set; } = new List<WadTexture>();
            public bool MergeIntoPages { get; set; }
        }

        public static bool ConsolidateTextures(IReadOnlyList<WadMesh> meshes, int padding, int texturePageSize)
        {
            if (meshes == null)
                return false;

            var targetMeshes = meshes.Where(mesh => mesh != null).ToList();
            if (targetMeshes.Count == 0 || targetMeshes.All(mesh => mesh.Polys.Count == 0))
                return false;

            var packingResult = PrepareTexturePacking(targetMeshes, true, padding, texturePageSize);
            if (!packingResult.MergeIntoPages)
                return false;

            ApplyTexturePacking(targetMeshes, packingResult, texturePageSize);
            return true;
        }

        private static TexturePackingResult PrepareTexturePacking(IReadOnlyList<WadMesh> meshes, bool cropTextures, int padding, int texturePageSize)
        {
            texturePageSize = Math.Clamp(texturePageSize, 1, 2048);

            var result = new TexturePackingResult();

            for (int i = 0; i < meshes.Count; i++)
                result.Meshes.Add(meshes[i].Clone());

            if (cropTextures)
                CropTextures(result.Meshes);

            var textures = CollectTextures(result.Meshes);
            foreach (var texture in textures)
            {
                result.TextureReferences.Add(texture.Hash, new WadTexture.AtlasReference
                {
                    Texture = texture
                });
            }

            result.MergeIntoPages = cropTextures && result.Meshes.SelectMany(mesh => mesh.Polys).All(poly =>
                poly.Texture.Texture.Image.Size.X <= texturePageSize &&
                poly.Texture.Texture.Image.Size.Y <= texturePageSize);

            result.Pages = result.MergeIntoPages
                ? Wad2.PackTexturesForExport(result.TextureReferences, padding, texturePageSize)
                : textures;

            result.Pages = result.Pages.Where(page => page.Image.Width > 0 && page.Image.Height > 0).ToList();
            return result;
        }

        private static void CropTextures(IReadOnlyList<WadMesh> meshes)
        {
            for (int meshIndex = 0; meshIndex < meshes.Count; meshIndex++)
            {
                var mesh = meshes[meshIndex];

                for (int polyIndex = 0; polyIndex < mesh.Polys.Count; polyIndex++)
                {
                    var poly = mesh.Polys[polyIndex];
                    var rect = poly.Texture.GetRect().Round();
                    var sourceImage = poly.Texture.Texture.Image;

                    int startX = (int)Math.Clamp(rect.Start.X, 0.0f, sourceImage.Width - 1.0f);
                    int startY = (int)Math.Clamp(rect.Start.Y, 0.0f, sourceImage.Height - 1.0f);
                    int endX = (int)Math.Clamp(rect.End.X, startX + 1.0f, (float)sourceImage.Width);
                    int endY = (int)Math.Clamp(rect.End.Y, startY + 1.0f, (float)sourceImage.Height);

                    rect = new Rectangle2(startX, startY, endX, endY);

                    var image = ImageC.CreateNew(Math.Max(1, endX - startX), Math.Max(1, endY - startY));
                    image.CopyFrom(0, 0, sourceImage, startX, startY, image.Width, image.Height);

                    var texture = poly.Texture;
                    texture.Texture = new WadTexture(image);
                    texture.TexCoord0 -= rect.Start;
                    texture.TexCoord1 -= rect.Start;
                    texture.TexCoord2 -= rect.Start;
                    texture.TexCoord3 -= rect.Start;

                    poly.Texture = texture;
                    mesh.Polys[polyIndex] = poly;
                }
            }
        }

        private static List<WadTexture> CollectTextures(IReadOnlyList<WadMesh> meshes)
        {
            var textures = new Dictionary<Hash, WadTexture>();

            for (int meshIndex = 0; meshIndex < meshes.Count; meshIndex++)
            {
                var mesh = meshes[meshIndex];

                for (int polyIndex = 0; polyIndex < mesh.Polys.Count; polyIndex++)
                {
                    var texture = (WadTexture)mesh.Polys[polyIndex].Texture.Texture;
                    if (!textures.ContainsKey(texture.Hash))
                        textures.Add(texture.Hash, texture);
                }
            }

            var textureList = textures.Values.ToList();
            textureList.Sort((x, y) => y.Image.Width.CompareTo(x.Image.Width));
            return textureList;
        }

        private static void ApplyTexturePacking(IReadOnlyList<WadMesh> meshes, TexturePackingResult packingResult, int texturePageSize)
        {
            texturePageSize = Math.Clamp(texturePageSize, 1, 2048);

            for (int meshIndex = 0; meshIndex < meshes.Count; meshIndex++)
            {
                var targetMesh = meshes[meshIndex];
                var sourceMesh = packingResult.Meshes[meshIndex];

                for (int polyIndex = 0; polyIndex < targetMesh.Polys.Count; polyIndex++)
                {
                    var sourcePoly = sourceMesh.Polys[polyIndex];
                    var packedTexture = packingResult.TextureReferences[((WadTexture)sourcePoly.Texture.Texture).Hash];
                    var targetPoly = targetMesh.Polys[polyIndex];
                    var texture = sourcePoly.Texture;
                    var offset = new Vector2(Math.Max(0.0f, packedTexture.Position.X), Math.Max(0.0f, packedTexture.Position.Y));

                    texture.Texture = packingResult.Pages[packedTexture.Atlas];
                    texture.TexCoord0 += offset;
                    texture.TexCoord1 += offset;
                    texture.TexCoord2 += offset;
                    texture.TexCoord3 += offset;

                    if (targetPoly.Texture.ParentArea.IsZero)
                        texture.ClearParentArea();
                    else
                        texture.SetParentArea(texturePageSize);

                    targetPoly.Texture = texture;
                    targetMesh.Polys[polyIndex] = targetPoly;
                }
            }
        }

#nullable enable

        /// <summary>Makes the model of one mesh for the exporters, and writes its textures next to the file.</summary>
        /// <param name="filePath">The file that the exporter writes.</param>
        /// <param name="settings">The export settings.</param>
        /// <param name="m">The mesh, whose name the textures get, with an underscore for each character that a file name cannot have.</param>
        /// <returns>The model.</returns>
        public static IOModel PrepareForExport(string filePath, IOGeometrySettings settings, WadMesh m)
        {
            var model = PrepareForExport(filePath, settings, [m], string.IsNullOrEmpty(m.Name) ? "UntitledMesh" : ToFileName(m.Name), 256);

            SaveTextures(model);

            return model;
        }

        // The name comes from a file or an extension, and must not lead to another folder. The characters are those of Windows, wherever this runs.
        private static string ToFileName(string name)
            => string.Concat(name.Select(static letter => letter < ' ' || "\"<>|:*?\\/".Contains(letter) ? '_' : letter));

        /// <summary>Writes the textures of a model of <see cref="PrepareForExport(string, IOGeometrySettings, IReadOnlyList{WadMesh}, string, int)"/> to the files that its materials name.</summary>
        /// <param name="model">The model.</param>
        internal static void SaveTextures(IOModel model)
        {
            foreach (var material in model.Materials.DistinctBy(static material => material.Page))
                material.Texture.Image.SaveToFile(material.Path);
        }

        /// <summary>Makes the model of several meshes that share their textures for the exporters, without writing anything.</summary>
        /// <param name="filePath">The file that the exporter writes, whose folder the textures go to.</param>
        /// <param name="settings">The export settings.</param>
        /// <param name="meshes">The meshes; the model has one mesh for each, in their order.</param>
        /// <param name="textureName">The begin of the names of the texture files.</param>
        /// <param name="texturePageSize">The size of the texture pages when the settings pack the textures.</param>
        /// <returns>The model.</returns>
        internal static IOModel PrepareForExport(string filePath, IOGeometrySettings settings, IReadOnlyList<WadMesh> meshes, string textureName, int texturePageSize)
        {
            var model = new IOModel();
            var packingResult = PrepareTexturePacking(meshes, settings.PackTextures, settings.PadPackedTextures ? 4 : 0, texturePageSize);
            var directory = Path.GetDirectoryName(filePath) ?? string.Empty;

            // Create the materials
            for (int i = 0; i < packingResult.Pages.Count; i++)
            {
                var page = packingResult.Pages[i];
                var path = Path.Combine(directory, textureName + "_" + i + ".png");

                model.Materials.Add(new IOMaterial(Material.Material_Opaque + "_" + i, page, path, false, false, 0, i));
                model.Materials.Add(new IOMaterial(Material.Material_OpaqueDoubleSided + "_" + i, page, path, false, true, 0, i));
                model.Materials.Add(new IOMaterial(Material.Material_AdditiveBlending + "_" + i, page, path, true, false, 0, i));
                model.Materials.Add(new IOMaterial(Material.Material_AdditiveBlendingDoubleSided + "_" + i, page, path, true, true, 0, i));
            }

            foreach (var mesh in packingResult.Meshes)
                model.Meshes.Add(CreateExportMesh(model, packingResult, mesh));

            return model;
        }

#nullable restore

        private static IOMesh CreateExportMesh(IOModel model, TexturePackingResult packingResult, WadMesh m)
        {
            var mesh = new IOMesh(m.Name);

            var texturePieces = packingResult.TextureReferences;
            var mergeIntoPages = packingResult.MergeIntoPages;
            var pages = packingResult.Pages;

            int lastIndex = 0;

            foreach (var p in m.Polys)
            {
                var poly = new IOPolygon(p.Shape == WadPolygonShape.Quad ? IOPolygonShape.Quad : IOPolygonShape.Triangle);

                mesh.Positions.Add(m.VertexPositions[p.Index0]);
                mesh.Positions.Add(m.VertexPositions[p.Index1]);
                mesh.Positions.Add(m.VertexPositions[p.Index2]);
                if (p.Shape == WadPolygonShape.Quad)
                {
                    mesh.Positions.Add(m.VertexPositions[p.Index3]);
                }

                if (m.HasNormals)
                {
                    mesh.Normals.Add(m.VertexNormals[p.Index0]);
                    mesh.Normals.Add(m.VertexNormals[p.Index1]);
                    mesh.Normals.Add(m.VertexNormals[p.Index2]);
                    if (p.Shape == WadPolygonShape.Quad)
                    {
                        mesh.Normals.Add(m.VertexNormals[p.Index3]);
                    }
                }

                var texture = texturePieces[((WadTexture)p.Texture.Texture).Hash];

                var offset = mergeIntoPages ?
                    new Vector2
                    (
                        Math.Max(0.0f, texture.Position.X),
                        Math.Max(0.0f, texture.Position.Y)
                    ) : Vector2.Zero;

                var size = mergeIntoPages ? pages[texture.Atlas].Image.Size : p.Texture.Texture.Image.Size;

                mesh.UV.Add((p.Texture.TexCoord0 + offset) / size);
                mesh.UV.Add((p.Texture.TexCoord1 + offset) / size);
                mesh.UV.Add((p.Texture.TexCoord2 + offset) / size);
                if (p.Shape == WadPolygonShape.Quad)
                {
                    mesh.UV.Add((p.Texture.TexCoord3 + offset) / size);
                }

                if (m.HasColors)
                {
                    mesh.Colors.Add(new Vector4(m.VertexColors[p.Index0], 1.0f));
                    mesh.Colors.Add(new Vector4(m.VertexColors[p.Index1], 1.0f));
                    mesh.Colors.Add(new Vector4(m.VertexColors[p.Index2], 1.0f));
                    if (p.Shape == WadPolygonShape.Quad)
                    {
                        mesh.Colors.Add(new Vector4(m.VertexColors[p.Index3], 1.0f));
                    }
                }
                else
                {
                    mesh.Colors.Add(Vector4.One);
                    mesh.Colors.Add(Vector4.One);
                    mesh.Colors.Add(Vector4.One);
                    if (p.Shape == WadPolygonShape.Quad)
                    {
                        mesh.Colors.Add(Vector4.One);
                    }
                }

                var mat = model.Materials[0];
                foreach (var mt in model.Materials)
                    if ((mergeIntoPages && mt.Page == texture.Atlas) ||
                        (!mergeIntoPages && mt.Texture == p.Texture.Texture))
                            if (mt.AdditiveBlending == (p.Texture.BlendMode >= BlendMode.Additive))
                                if (mt.DoubleSided == p.Texture.DoubleSided)
                                    if (mt.Shininess == 0)
                                        mat = mt;

                poly.Indices.Add(lastIndex + 0);
                poly.Indices.Add(lastIndex + 1);
                poly.Indices.Add(lastIndex + 2);
                if (p.Shape == WadPolygonShape.Quad)
                {
                    poly.Indices.Add(lastIndex + 3);
                }

                if (!mesh.Submeshes.ContainsKey(mat))
                    mesh.Submeshes.Add(mat, new IOSubmesh(mat));

                mesh.Submeshes[mat].Polygons.Add(poly);
                lastIndex += (p.Shape == WadPolygonShape.Quad ? 4 : 3);
            }

            return mesh;
        }

        public static WadMesh Empty { get; } = new WadMesh() { Name = string.Empty };
    }
}
