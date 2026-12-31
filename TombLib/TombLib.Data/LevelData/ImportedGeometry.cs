#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TombLib.GeometryIO;
using TombLib.Graphics;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData
{
    public class ImportedGeometryTexture : Texture
    {
        public ImportedGeometryTexture(string absolutePath)
        {
            AbsolutePath = absolutePath;
            Image = ImageC.FromFile(absolutePath);
            Image.ReplaceColor(new ColorC(255, 0, 255, 255), new ColorC(0, 0, 0, 0));
        }

        private ImportedGeometryTexture(ImportedGeometryTexture other) => Assign(other);

        public void Assign(ImportedGeometryTexture other)
        {
            AbsolutePath = other.AbsolutePath;
            Image = other.Image;
        }

        public override Texture Clone() => new ImportedGeometryTexture(this);

        public override int GetHashCode() => AbsolutePath.GetHashCode();
    }

    public struct ImportedGeometryVertex
    {
        public Vector3 Position;
        public Vector2 UV;
        public Vector3 Color;
        public Vector3 Normal;
    }

    public sealed class ImportedGeometryMesh(string name)
    {
        public string Name { get; } = name;
        public bool HasVertexColors { get; set; }

        /// <summary>Gets or sets a value indicating whether the normals are those of the file, which says with them which edges are hard.</summary>
        public bool HasFileNormals { get; set; }

        public List<ImportedGeometryVertex> Vertices { get; } = [];
        public List<int> Indices { get; } = [];
        public Dictionary<Material, Submesh> Submeshes { get; } = [];
        public BoundingBox BoundingBox { get; private set; }

        private MeshPickIndex<ImportedGeometryPicker>? _picker;

        internal void Pick(Ray ray, ref MeshPickHit hit)
        {
            if (_picker is not null)
            {
                _picker.Pick(ray, ref hit);
                return;
            }

            if (!Collision.RayIntersectsBox(ray, BoundingBox, out float entry) || entry >= hit.Distance)
                return;

            var picker = new ImportedGeometryPicker(this);
            int count = Indices.Count / 3;

            for (int i = 0; i < count; i++)
                picker.PickFace(i, ray, ref hit);
        }

        internal void Rebuild()
        {
            Indices.Clear();

            foreach (var submesh in Submeshes.Values)
            {
                submesh.BaseIndex = Indices.Count;
                Indices.AddRange(submesh.Indices);
            }

            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);

            foreach (var vertex in Vertices)
            {
                min = Vector3.Min(min, vertex.Position);
                max = Vector3.Max(max, vertex.Position);
            }

            BoundingBox = new BoundingBox(min, max);
            _picker = MeshPickIndex<ImportedGeometryPicker>.Create(new ImportedGeometryPicker(this), Indices.Count / 3, BoundingBox);
        }
    }

    public struct ImportedGeometryInfo
    {
        public static readonly ImportedGeometryInfo Default = new ImportedGeometryInfo { Name = "Unnamed", Path = "", Scale = 1, FlipZ = true, MappedUV = true, FlipUV_V = true };

        public string Name { get; set; }
        public string Path { get; set; }
        public float Scale { get; set; }

        public bool SwapXY { get; set; }
        public bool SwapXZ { get; set; }
        public bool SwapYZ { get; set; }
        public bool FlipX { get; set; }
        public bool FlipY { get; set; }
        public bool FlipZ { get; set; }
        public bool MappedUV { get; set; }
        public bool FlipUV_V { get; set; }
        public bool InvertFaces { get; set; }

        public ImportedGeometryInfo(string path, IOGeometrySettings settings)
        {
            Name = PathC.GetFileNameWithoutExtensionTry(path);
            Path = path;
            Scale = settings.Scale;
            SwapXY = settings.SwapXY;
            SwapXZ = settings.SwapXZ;
            SwapYZ = settings.SwapYZ;
            InvertFaces = settings.InvertFaces;
            FlipX = settings.FlipX;
            FlipY = settings.FlipY;
            FlipZ = settings.FlipZ;
            MappedUV = settings.MappedUV;
            FlipUV_V = settings.FlipUV_V;
        }
    }

    // ImportedGeometry is not actually IWadObject. This interface here is a hack against TRTombalization
    // unless whole item selection workflow is fully rewritten.

    public class ImportedGeometry : IWadObject, ICloneable, IReloadableResource, IEquatable<ImportedGeometry>
    {

        private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

        public class UniqueIDType { }

        public sealed class Model(float scale)
        {
            private readonly struct MeshGroup(List<ImportedGeometryMesh> meshes) : IPickGeometry
            {
                public BoundingBox GetFaceBounds(int face) => meshes[face].BoundingBox;
                public void PickFace(int face, Ray ray, ref MeshPickHit hit) => meshes[face].Pick(ray, ref hit);
            }

            private MeshPickIndex<MeshGroup>? _meshIndex;

            /// <summary>Conservative local bounds of the rebuilt vertices for culling before GPU upload.</summary>
            public BoundingSphere RenderBounds { get; private set; }

            public float Scale { get; } = scale;
            public BoundingBox BoundingBox { get; internal set; }
            public List<ImportedGeometryMesh> Meshes { get; } = [];
            public List<Material> Materials { get; } = [];
            public int TotalTriangles => Meshes.Sum(mesh => mesh.Indices.Count / 3);

            /// <summary>Tests the rendered triangles and updates the nearest hit in world units.</summary>
            public bool TryPick(Matrix4x4 transform, Ray ray, ref float nearest, bool alphaTest = false,
                bool bilinearFilter = false, bool hideTransparentFaces = false)
                => TryPick(transform, ray, ref nearest, out _, alphaTest, bilinearFilter, hideTransparentFaces);

            /// <summary>Tests the rendered triangles as the other method does, and tells which way the triangle faces.</summary>
            public bool TryPick(Matrix4x4 transform, Ray ray, ref float nearest, out Vector3 normal, bool alphaTest = false,
                bool bilinearFilter = false, bool hideTransparentFaces = false)
            {
                normal = default;

                if (!ray.TryToLocal(transform, out var local, out float scale))
                    return false;

                var hit = new MeshPickHit(nearest * scale, includeBackfaces: true)
                {
                    AlphaTest = alphaTest,
                    BilinearFilter = bilinearFilter,
                    HideTransparentFaces = hideTransparentFaces
                };

                if (_meshIndex is not null)
                {
                    _meshIndex.Pick(local, ref hit);
                }
                else
                {
                    foreach (var mesh in Meshes)
                        mesh.Pick(local, ref hit);
                }

                if (hit.Face < 0)
                    return false;

                nearest = hit.Distance / scale;
                normal = hit.GetNormal(transform, ray);
                return true;
            }

            public void UpdateBuffers()
            {
                var bounds = new BoundingBox(new Vector3(float.MaxValue), new Vector3(float.MinValue));

                foreach (var mesh in Meshes)
                {
                    mesh.Rebuild();
                    bounds = bounds.Union(mesh.BoundingBox);
                }

                // Rebuild from the current vertices, including edits made after import.
                _meshIndex = MeshPickIndex<MeshGroup>.Create(new MeshGroup(Meshes), Meshes.Count, bounds);
                RenderBounds = bounds.Minimum.X <= bounds.Maximum.X
                    ? new BoundingSphere(bounds.Center, bounds.Size.Length() * 0.5f)
                    : default;
            }
        }

        public UniqueIDType UniqueID { get; } = new UniqueIDType();
        public ImportedGeometryInfo Info { get; internal set; } = ImportedGeometryInfo.Default;
        /// <summary>
        /// Gets the meshes and materials read from the file, as plain data that the renderers, the picking and the compilers share, or
        /// <see langword="null"/> when the file did not load (see <see cref="LoadException"/>). No graphics device is needed to load it.
        /// </summary>
        public Model? LoadedModel { get; private set; }
        public List<ImportedGeometryTexture> Textures { get; private set; } = new List<ImportedGeometryTexture>();

        public IWadObjectId? Id => null;
        public string ToString(TRVersion.Game gameVersion) => Info.Name;

        public ReloadableResourceType ResourceType { get { return ReloadableResourceType.ImportedGeometry; } }
        public Exception? LoadException { get; set; }
        public IEnumerable<FileFormat> FileExtensions => BaseGeometryImporter.FileExtensions;
        public List<IReloadableResource> GetResourceList(LevelSettings settings) => settings.ImportedGeometries.Select(i => (IReloadableResource)i).ToList();

        public string GetPath() => Info.Path;
        public void SetPath(LevelSettings settings, string path)
        {
            var newInfo = Info;
            newInfo.Path = path;
            settings.ImportedGeometryUpdate(this, newInfo);
        }

        public void Update(LevelSettings settings, Dictionary<string, Texture> absolutePathTextureLookup, ImportedGeometryInfo info)
        {
            Info = info;
            LoadException = null;
            LoadedModel = null;
            Textures.Clear();

            try
            {
                string importedGeometryPath = settings.MakeAbsolute(info.Path);
                string importedGeometryDirectory = Path.GetDirectoryName(importedGeometryPath) ?? string.Empty;

                // Invoke the TombLib geometry import code
                var settingsIO = new IOGeometrySettings
                {
                    Scale = info.Scale,
                    SwapXY = info.SwapXY,
                    SwapXZ = info.SwapXZ,
                    SwapYZ = info.SwapYZ,
                    FlipX = info.FlipX,
                    FlipY = info.FlipY,
                    FlipZ = info.FlipZ,
                    FlipUV_V = info.FlipUV_V,
                    InvertFaces = info.InvertFaces,
                    UseVertexColor = true
                };

                BaseGeometryImporter importer = BaseGeometryImporter.CreateForFile(importedGeometryPath, settingsIO, absoluteTexturePath =>
                {
                    return GetOrAddTexture(absolutePathTextureLookup, importedGeometryDirectory, absoluteTexturePath);
                });
                var tmpModel = importer.ImportFromFile(importedGeometryPath);

                // Integrity checks
                if (tmpModel.Materials.Count == 0)
                    throw new Exception("No valid materials found");
                if (tmpModel.Meshes.Count == 0)
                    throw new Exception("No valid mesh data found");

                LoadedModel = BuildModel(tmpModel, info);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exc)
            {
                LoadException = exc;
                LoadedModel = null;
                s_logger.Warn(exc, "Unable to load model \"" + info.Name + "\" from \"" + info.Path + "\" because an exception occurred during loading.");
            }
        }

        private static Model BuildModel(IOModel tmpModel, ImportedGeometryInfo info)
        {
            var model = new Model(info.Scale) { BoundingBox = tmpModel.BoundingBox };

            // Create materials
            foreach (var tmpMaterial in tmpModel.Materials)
            {
                var material = new Material(tmpMaterial.Name);
                material.Texture = tmpMaterial.Texture;
                material.AdditiveBlending = tmpMaterial.AdditiveBlending;
                material.DoubleSided = tmpMaterial.DoubleSided;
                model.Materials.Add(material);
            }

            // Loop for each mesh loaded in scene
            foreach (var mesh in tmpModel.Meshes)
            {
                // Make sure we always have correct normals
                if (mesh.Normals.Count == 0)
                    mesh.CalculateNormals();

                var modelMesh = new ImportedGeometryMesh(mesh.Name);

                modelMesh.HasVertexColors = (mesh.Colors.Count != 0);
                modelMesh.HasFileNormals = mesh.HasFileNormals;

                foreach (var tmpSubmesh in mesh.Submeshes)
                {
                    var material = model.Materials[tmpModel.Materials.IndexOf(tmpSubmesh.Value.Material)];
                    var submesh = new Submesh(material);

                    foreach (var tmpPoly in tmpSubmesh.Value.Polygons)
                    {
                        // The room compiler expects disjoint triangles, including both halves of a quad.
                        ReadOnlySpan<byte> corners = [0, 1, 2, 0, 2, 3];
                        int count = tmpPoly.Shape == IOPolygonShape.Quad ? 6 : 3;

                        foreach (var corner in corners[..count])
                        {
                            int index = tmpPoly.Indices[corner];
                            submesh.Indices.Add(modelMesh.Vertices.Count);
                            modelMesh.Vertices.Add(new ImportedGeometryVertex
                            {
                                Position = mesh.Positions[index],
                                Color = index < mesh.Colors.Count ? mesh.Colors[index].To3() : Vector3.One,
                                UV = index < mesh.UV.Count ? mesh.UV[index] : Vector2.Zero,
                                Normal = index < mesh.Normals.Count ? mesh.Normals[index] : Vector3.Zero
                            });
                        }
                    }

                    modelMesh.Submeshes.Add(material, submesh);
                }

                model.Meshes.Add(modelMesh);
            }

            model.UpdateBuffers();
            return model;
        }

        private Texture? GetOrAddTexture(Dictionary<string, Texture> absolutePathTextureLookup, string importedGeometryDirectory, string texturePath)
        {
            if (string.IsNullOrEmpty(texturePath))
                return null;
            string absolutePath = Path.GetFullPath(Path.Combine(importedGeometryDirectory, texturePath));

            // Is this texture already loaded?
            {
                Texture? texture;
                if (absolutePathTextureLookup.TryGetValue(absolutePath, out texture))
                {
                    // Make sure the texture is already listed under this object
                    var importedGeometryTexture = texture as ImportedGeometryTexture;
                    if (importedGeometryTexture != null && !Textures.Contains(importedGeometryTexture))
                        Textures.Add(importedGeometryTexture);

                    // Use texture
                    return texture;
                }
            }

            // Add a new imported geometry texture
            var newTexture = new ImportedGeometryTexture(absolutePath);
            Textures.Add(newTexture);
            absolutePathTextureLookup.Add(absolutePath, newTexture);
            return newTexture;
        }

        public void Assign(ImportedGeometry other)
        {
            LoadException = other.LoadException;
            Info = other.Info;
            LoadedModel = other.LoadedModel;
            Textures = other.Textures;
        }

        public ImportedGeometry Clone()
        {
            var result = (ImportedGeometry)MemberwiseClone();

            // Updating a geometry clears and refills its texture list, which must not change the list of the copy.
            result.Textures = [.. Textures];
            return result;
        }
        object ICloneable.Clone() => Clone();

        public bool Equals(ImportedGeometry? other) => other is not null && UniqueID == other.UniqueID && Info.Equals(other.Info);
        public override bool Equals(object? other) => other is ImportedGeometry importedGeometry && Equals(importedGeometry);

        public override int GetHashCode() => UniqueID.GetHashCode();
    }

    public class ImportedGeometryComparer : IEqualityComparer<ImportedGeometry>
    {
        private LevelSettings _settings;

        public ImportedGeometryComparer(LevelSettings settings)
        {
            _settings = settings;
        }
        
        public bool Equals(ImportedGeometry? x, ImportedGeometry? y)
        {
            if (x is null || y is null)
                return ReferenceEquals(x, y);

            return (x.Info.FlipUV_V == y.Info.FlipUV_V &&
                    x.Info.FlipX == y.Info.FlipX &&
                    x.Info.FlipY == y.Info.FlipY &&
                    x.Info.FlipZ == y.Info.FlipZ &&
                    x.Info.InvertFaces == y.Info.InvertFaces &&
                    _settings.MakeAbsolute(x.Info.Name).Equals(_settings.MakeAbsolute(y.Info.Name)) &&
                    x.Info.Path == y.Info.Path &&
                    x.Info.Scale == y.Info.Scale &&
                    x.Info.SwapXY == y.Info.SwapXY &&
                    x.Info.SwapXZ == y.Info.SwapXZ &&
                    x.Info.SwapYZ == y.Info.SwapYZ);
        }

        public int GetHashCode(ImportedGeometry obj)
        {
            string info = obj.Info.FlipUV_V.ToString() + "|" +
                          obj.Info.FlipX.ToString() + "|" +
                          obj.Info.FlipY.ToString() + "|" +
                          obj.Info.FlipZ.ToString() + "|" +
                          obj.Info.InvertFaces.ToString() + "|" +
                          obj.Info.Name.ToString() + "|" +
                          obj.Info.Path.ToString() + "|" +
                          obj.Info.Scale.ToString() + "|" +
                          obj.Info.SwapXY.ToString() + "|" +
                          obj.Info.SwapXZ.ToString() + "|" +
                          obj.Info.SwapYZ.ToString();
            return (info.GetHashCode());
        }
    }
}
