using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TombLib.IO;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.TombEngine
{
    public class TombEngineTexInfoManager
    {
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();

        private const int _minimumPadding = 1;
        private const int _minimumTileSize = 4096;
        private const float _animTextureLookupMargin = 5.0f;

        // We need to keep level reference for padding and bumpmap references.

        protected readonly Level _level;
        protected readonly IProgressReporter _progressReporter;

        // Defines if all data has been laid out and texture manager is in finalized state.
        // If user tries to add textures after that, texture manager will throw an exception.

        private bool _dataHasBeenLaidOut = false;

        // Two lists of animated textures contain reference animation versions for each sequence
        // and actual found animated texture sequences in rooms. When compiler encounters a tile
        // which is similar to one of the reference animation versions, it copies it into actual
        // animations list with all respective frames. Any new comparison is made with actual
        // animation sequences at first, so next found similar tile will refer to already existing
        // animation version.
        // On packing, list of actual anim textures is added to main ParentTextures list, so only
        // versions existing in level file are added to texinfo list. Rest from reference list
        // is ignored.

        private List<ParentAnimatedTexture> _referenceAnimTextures = new List<ParentAnimatedTexture>();
        private List<ParentAnimatedTexture> _actualAnimTextures = new List<ParentAnimatedTexture>();

        // UVRotate count should be placed after anim texture data to identify how many first anim seqs
        // should be processed using UVRotate engine function

        public int UvRotateCount => _actualAnimTextures.Count(seq => seq.Origin.IsUvRotate);

        // List of parent textures should contain all "ancestor" texture areas in which all variations
        // are placed, including mirrored and rotated ones.

        private readonly TextureAreaCollection _parentRoomTextureAreas = new(TexInfoLookupRules.TombEngine);
        private readonly TextureAreaCollection _parentMoveableTextureAreas = new(TexInfoLookupRules.TombEngine);
        private readonly TextureAreaCollection _parentStaticTextureAreas = new(TexInfoLookupRules.TombEngine);

        // MaxTileSize defines maximum size to which parent can be inflated by incoming child, if
        // inflation is allowed.

        private ushort MaxTileSize = _minimumTileSize;

        // If padding value is 0, 1 px padding will be forced on object textures anyway,
        // because yet we don't have a mechanism to specify UV adjustment in converted WADs.

        private ushort _padding = 8;

        // TexInfoCount is internally a "reference counter" which is also used to get new TexInfo IDs.
        // Since generation of TexInfos is an one-off serialized process, we can safely use it in
        // serial manner as well.

        public int TexturesCount { get; private set; } = 0;

        // Final texture pages 
        public List<TombEngineAtlas> RoomsAtlas { get; private set; }
        public List<TombEngineAtlas> MoveablesAtlas { get; private set; }
        public List<TombEngineAtlas> StaticsAtlas { get; private set; }
        public List<TombEngineAtlas> AnimatedAtlas { get; private set; }


        // Precompiled object textures are kept in this dictionary.
        private SortedDictionary<int, ObjectTexture> _objectTextures;

        // Precompiled anim texture indices are kept separately to avoid
        // messing up after texture page cleanup.
        private List<List<int>> _animTextureIndices;

        // Expose the latter publicly, because TRNG compiler needs it
        public ReadOnlyCollection<KeyValuePair<AnimatedTextureSet, ReadOnlyCollection<int>>> AnimatedTextures
        {
            get
            {
                var result = new List<KeyValuePair<AnimatedTextureSet, ReadOnlyCollection<int>>>();
                for (int i = 0; i < _animTextureIndices.Count; i++)
                    result.Add(new KeyValuePair<AnimatedTextureSet, ReadOnlyCollection<int>>
                        (_actualAnimTextures[i].Origin, _animTextureIndices[i].AsReadOnly()));
                return result.AsReadOnly();
            }
        }

        // ParentAnimatedTexture contains all precompiled frames of a specific anim texture set.
        // Since animated textures can overlap (especially with animators), we store list of frames
        // as a list of parents. Children and parents are added in sequential order, so no sorting
        // must be made on CompiledAnimation.

        private class ParentAnimatedTexture
        {
            // Copies the frames with the blend mode and the pages of the face that shows them.
            public ParentAnimatedTexture CopyFor(in TextureRequest request)
            {
                var result = new ParentAnimatedTexture(Origin) { ShowsPart = ShowsPart };

                foreach (var parent in CompiledAnimation.Parents)
                {
                    var newParent = new ParentTextureArea(parent.Area, parent.Texture, request.Destination);

                    foreach (var child in parent.Children)
                        newParent.AddChild(child.CopyWith(request.Area.BlendMode));

                    result.CompiledAnimation.Add(newParent);
                }

                return result;
            }

            public AnimatedTextureSet Origin;

            // Whether the frames are cut to a part (AnimatedTexturePart). Only a face that shows that part of a frame
            // takes it; a face that shows the same pixels as an ordinary texture stays still.
            public bool ShowsPart;

            public readonly TextureAreaCollection CompiledAnimation = new(TexInfoLookupRules.TombEngine);

            public ParentAnimatedTexture(AnimatedTextureSet origin)
            {
                Origin = origin;
            }
        }

        public class ObjectTexture
        {
            public VectorInt2[] TexCoord = new VectorInt2[4];
            public Vector2[] TexCoordFloat = new Vector2[4];

            public bool IsForTriangle;
            public TextureDestination Destination;
            public BlendMode BlendMode;
            public BumpMappingLevel BumpLevel;

            public int AtlasIndex;
            public VectorInt2 AtlasDimensions;

            internal ObjectTexture(ParentTextureArea parent, ChildTextureArea child, int atlasIndex, VectorInt2 atlasSize, float maxTextureSize)
            {
                BlendMode = child.BlendMode;
                BumpLevel = parent.GetBumpLevel();
                Destination = parent.Destination;
                IsForTriangle = child.IsForTriangle;
                AtlasIndex = atlasIndex;
                AtlasDimensions = atlasSize;

                for (int i = 0; i < child.RelCoord.Length; i++)
                {
                    var coord = child.RelCoord[i] + parent.PicturePosition;

                    // Clamp coordinates that are possibly out of bounds
                    coord.X = (float)MathC.Clamp(coord.X, 0, maxTextureSize);
                    coord.Y = (float)MathC.Clamp(coord.Y, 0, maxTextureSize);

                    // Float coordinates must be in 0.0f ... 1.0f range
                    TexCoordFloat[i] = coord;
                    TexCoordFloat[i].X /= (float)AtlasDimensions.X;
                    TexCoordFloat[i].Y /= (float)AtlasDimensions.Y;

                    // Pack coordinates into 2-byte set (whole and frac parts)
                    TexCoord[i] = new VectorInt2((((int)Math.Truncate(coord.X)) << 8) + (int)(Math.Floor(coord.X % 1.0f * (float)(maxTextureSize - 1))),
                                                 (((int)Math.Truncate(coord.Y)) << 8) + (int)(Math.Floor(coord.Y % 1.0f * (float)(maxTextureSize - 1))));
                }

                if (child.IsForTriangle)
                    TexCoord[3] = TexCoord[2];
            }

            public Rectangle2 GetRect()
            {
                if (IsForTriangle)
                    return Rectangle2.FromCoordinates(TexCoord[0], TexCoord[1], TexCoord[2]);
                else
                    return Rectangle2.FromCoordinates(TexCoord[0], TexCoord[1], TexCoord[2], TexCoord[3]);
            }
        }

        public TombEngineTexInfoManager(Level level, IProgressReporter progressReporter, int maxTileSize = -1)
        {
            _level = level;
            _padding = (ushort)level.Settings.TexturePadding;
            _progressReporter = progressReporter;

            if (maxTileSize > 0 && MathC.IsPowerOf2(maxTileSize))
            {
                MaxTileSize = (ushort)maxTileSize;
            }
            else
            {
                MaxTileSize = (ushort)_minimumTileSize;
            }

            GenerateAnimLookups(_level.Settings.AnimatedTextureSets, TextureDestination.RoomOrAggressive);  // Generate anim texture lookup table

            foreach (var wad in _level.Settings.Wads)
            {
                var usedMoveablesTextures = wad.Wad.Moveables
                    .SelectMany(m => m.Value.Meshes)
                    .SelectMany(msh => msh.Polys)
                    .Select(p => p.Texture.Texture)
                    .Distinct()
                    .ToList();

                GenerateAnimLookups(wad.Wad.AnimatedTextureSets
                    .Where(s => s.Frames.Any(f => usedMoveablesTextures.Contains(f.Texture)))
                    .ToList(), TextureDestination.Moveable);

                var usedStaticsTextures = wad.Wad.Statics
                   .Select(m => m.Value.Mesh)
                   .SelectMany(m => m.Polys)
                   .Select(p => p.Texture.Texture)
                   .Distinct()
                   .ToList();

                GenerateAnimLookups(wad.Wad.AnimatedTextureSets
                    .Where(s => s.Frames.Any(f => usedStaticsTextures.Contains(f.Texture)))
                    .ToList(), TextureDestination.Static);
            }

        }

        public struct Result
        {
            // TexInfoIndex is saved as int for forward compatibility with engines such as TombEngine.
            public int TexInfoIndex;

            // Rotation value indicate that incoming TextureArea should be rotated N times. 
            // This approach allows to tightly pack TexInfos in same manner as tom2pc does.
            // As result, CreateFace3/4 should return a face with changed index order.
            public byte Rotation;

            public bool Animated;

            public TombEnginePolygon CreateTombEnginePolygon3(int[] indices, BlendMode blendMode, int materialIndex, List<TombEngineVertex> vertices)
            {
                if (indices.Length != 3)
                    throw new ArgumentOutOfRangeException(nameof(indices.Length));

                int objectTextureIndex = TexInfoIndex;
                int[] transformedIndices = FaceCorners.Turn(indices, Rotation);

                var polygon = new TombEnginePolygon();
                polygon.Shape = TombEnginePolygonShape.Triangle;
                polygon.Indices.AddRange(transformedIndices);
                polygon.TextureId = objectTextureIndex;
                polygon.MaterialIndex = materialIndex;
                polygon.BlendMode = (byte)blendMode;
                polygon.Animated = Animated;

                if (vertices != null)
                {
                    // Calculate the normal
                    var e1 = vertices[polygon.Indices[1]].Position - vertices[polygon.Indices[0]].Position;
                    var e2 = vertices[polygon.Indices[2]].Position - vertices[polygon.Indices[0]].Position;
                    polygon.Normal = Vector3.Normalize(Vector3.Cross(e1, e2));
                }

                return polygon;
            }

            public TombEnginePolygon CreateTombEnginePolygon4(int[] indices, BlendMode blendMode, int materialIndex, List<TombEngineVertex> vertices)
            {
                if (indices.Length != 4)
                    throw new ArgumentOutOfRangeException(nameof(indices.Length));

                int objectTextureIndex = TexInfoIndex;
                int[] transformedIndices = FaceCorners.Turn(indices, Rotation);

                var polygon = new TombEnginePolygon();
                polygon.Shape = TombEnginePolygonShape.Quad;
                polygon.Indices.AddRange(transformedIndices);
                polygon.TextureId = objectTextureIndex;
                polygon.MaterialIndex = materialIndex;
                polygon.BlendMode = (byte)blendMode;
                polygon.Animated = Animated;

                if (vertices != null)
                {
                    // Calculate the normal
                    Vector3 e1 = vertices[polygon.Indices[1]].Position - vertices[polygon.Indices[0]].Position;
                    Vector3 e2 = vertices[polygon.Indices[2]].Position - vertices[polygon.Indices[0]].Position;
                    polygon.Normal = Vector3.Normalize(Vector3.Cross(e1, e2));
                }

                return polygon;
            }
        }

        // Gets the texture info of the animation frame that a face shows, if the animation has one.

        private static Result? FindFrame(TextureRequest request, ParentAnimatedTexture animation, bool anyBlendMode)
        {
            if (animation.CompiledAnimation.FindNear(request, _animTextureLookupMargin, anyBlendMode, false) is not { } match)
                return null;

            match.Parent.Use(request);
            return new Result { TexInfoIndex = match.Child.TexInfoIndex, Rotation = match.Rotation, Animated = true };
        }

        // Gets the texture info for what a face asks for.

        public Result AddTexture(TextureRequest request)
        {
            if (_dataHasBeenLaidOut)
                throw new InvalidOperationException("Data has been already laid out for this TexInfoManager. Reinitialize it if you want to restart texture collection.");

            // Try to compare incoming texture with existing anims and return animation frame
            foreach (var actualTex in _actualAnimTextures)
            {
                if (actualTex.ShowsPart)
                    continue;

                if (FindFrame(request, actualTex, false) is { } existing)
                    return existing;
            }

            // Now try to compare incoming texture with lookup anim seq table
            foreach (var refTex in _referenceAnimTextures)
            {
                // If reference set found, generate actual one and immediately return fresh result
                if (FindFrame(request, refTex, true).HasValue)
                {
                    GenerateAnimTexture(refTex, request);
                    return AddTexture(request);
                }
            }

            // The group texturing tools spread a frame over several faces, so look for a frame of which the texture is a part
            if (request.Destination == TextureDestination.RoomOrAggressive
                && AnimatedTexturePart.Find(_level.Settings.AnimatedTextureSets, request.Area, request.IsForTriangle, _animTextureLookupMargin) is { } part)
            {
                return AddAnimatedTexturePart(part, request.IsForTriangle);
            }

            // No animated textures identified, add texture as ordinary one
            return AddOrdinaryTexture(request);
        }

        // Gets the texture info of a part of an animation frame, from the animation of that part which another face already
        // made or else from a new one.

        private Result AddAnimatedTexturePart(AnimatedTexturePart part, bool isForTriangle)
        {
            var request = new TextureRequest(part.Shown, TextureDestination.RoomOrAggressive, isForTriangle);

            foreach (var actualTex in _actualAnimTextures)
            {
                if (actualTex.ShowsPart && actualTex.Origin == part.Origin && FindIn(actualTex) is { } existing)
                    return existing;
            }

            var reference = new ParentAnimatedTexture(part.Origin) { ShowsPart = true };
            var frames = part.CutFrames(isForTriangle);

            for (int index = 0; index < frames.Count; index++)
                AddFrame(frames[index], index, reference.CompiledAnimation, TextureDestination.RoomOrAggressive, isForTriangle);

            GenerateAnimTexture(reference, request);

            return FindIn(_actualAnimTextures[^1]) ?? throw new InvalidOperationException("The part of an animation frame is not in the animation made from it.");

            Result? FindIn(ParentAnimatedTexture animation)
            {
                return animation.CompiledAnimation.FindNear(request, AnimatedTexturePart.LookupMargin, false, false) is { } match
                    ? new Result { TexInfoIndex = match.Child.TexInfoIndex, Rotation = match.Rotation, Animated = true }
                    : null;
            }
        }

        // Gets the texture info of an area that belongs to no animation, a new one when no face showed the area before.

        private Result AddOrdinaryTexture(TextureRequest request)
        {
            var parentTextures = request.Destination switch
            {
                TextureDestination.Moveable => _parentMoveableTextureAreas,
                TextureDestination.Static => _parentStaticTextureAreas,
                _ => _parentRoomTextureAreas
            };

            if (parentTextures.Find(request) is not { } match)
            {
                match = parentTextures.Add(request);
                match.Child.TexInfoIndex = TexturesCount++;
            }

            match.Parent.Use(request);
            return new Result { TexInfoIndex = match.Child.TexInfoIndex, Rotation = match.Rotation };
        }

        // Adds a frame to an animation. It is not compared with the others, because an animation can show the same area more than once.

        private void AddFrame(TextureArea frame, int frameNumber, TextureAreaCollection animation, TextureDestination destination, bool isForTriangle)
            => animation.Add(frame, destination, isForTriangle, MaxTileSize).Child.FrameNumber = frameNumber;

        // Generates list of dummy lookup animated textures.

        private void GenerateAnimLookups(List<AnimatedTextureSet> sets, TextureDestination destination)
        {
            // Create all possible versions of each animation, including mirrored and rotated ones. Later on, when parsing
            // actual TextureAreas from faces, we will compare them with this "lookup table" and will be able to quickly
            // return desired variation ID without complicated in-place calculations.

            foreach (var set in sets)
                foreach (var variation in AnimatedTextureVariations.Of(set))
                {
                    var refAnim = new ParentAnimatedTexture(set);

                    // Make frames, including repeat versions
                    for (int index = 0; index < variation.Frames.Count; index++)
                    {
                        // The frames that scroll start at the top, as the faces that show them. The others keep their corners, since an animator can turn them.
                        var frame = variation.Frames[index];
                        AddFrame(set.IsUvRotate ? frame.GetCanonicalTexture(variation.IsForTriangle) : frame, index, refAnim.CompiledAnimation, destination, variation.IsForTriangle);
                    }

                    _referenceAnimTextures.Add(refAnim);
                }
        }

        // Generates real animated texture sequence from reference lookup.

        private void GenerateAnimTexture(ParentAnimatedTexture reference, TextureRequest request)
        {
            var refCopy = reference.CopyFor(request);

            // Sort and assign TexInfo indices for frames by the order they were created in reference animation
            var orderedFrameList = refCopy.CompiledAnimation.Parents.SelectMany(x => x.Children).OrderBy(c => c.FrameNumber);
            foreach (var frame in orderedFrameList)
                frame.TexInfoIndex = TexturesCount++;

            _actualAnimTextures.Add(refCopy);
        }

        // Maps parent texture areas on the proposed texture map.
        // This step only prepares for actual image data layout, actual layout is done in BuildTextureMap.

        private int PlaceTexturesInMap(IReadOnlyList<ParentTextureArea> textures)
        {
            if (textures.Count == 0)
                return 0;

            var packer = new PagePacker(new VectorInt2(MaxTileSize, MaxTileSize));
            int padding = _padding == 0 ? _minimumPadding : _padding;

            foreach (var texture in textures)
            {
                // Get the size of the quad surrounding texture area, typically should be the texture area itself
                VectorInt2 size = texture.Size;

                // Calculate adaptive padding at all sides
                var texturePadding = PagePadding.Fit(size, padding, MaxTileSize);

                (texture.Page, texture.PositionInPage) = packer.Add(texturePadding.Around(size));
                texture.Padding = texturePadding;
            }

            return packer.PageCount;
        }

        private VectorInt2 PlaceAnimatedTexturesInMap(IReadOnlyList<ParentTextureArea> textures, bool uvrotate)
        {
            if (textures.Count == 0)
            {
                return VectorInt2.Zero;
            }

            // UVRotate textures are unpadded, and their atlas starts at the size of the first one
            int padding = uvrotate ? 0 : (_padding == 0 ? _minimumPadding : _padding);
            var startSize = uvrotate ? textures[0].Size : new VectorInt2(256, 256);

            var paddings = new PagePadding[textures.Count];
            var paddedSizes = new VectorInt2[textures.Count];

            for (int i = 0; i < textures.Count; i++)
            {
                // Get the size of the quad surrounding texture area, typically should be the texture area itself
                VectorInt2 size = textures[i].Size;

                paddings[i] = PagePadding.Fit(size, padding, MaxTileSize);
                paddedSizes[i] = paddings[i].Around(size);
            }

            (VectorInt2 atlasSize, VectorInt2[] positions) = GrowingAtlas.Pack(paddedSizes, startSize, 256);

            for (int i = 0; i < textures.Count; i++)
            {
                textures[i].Padding = paddings[i];
                textures[i].Page = 0;
                textures[i].PositionInPage = positions[i];
            }

            return atlasSize;
        }

        private class SidecarLoadingCacheEntry
        {
            public int MaterialType { get; set; }
            public string NormalMapPath { get; set; }
            public string HeightMapPath { get; set; }
            public string SpecularMapPath { get; set; }
            public string AmbientOcclusionMapPath { get; set; }
            public string RoughnessMapPath { get; set; }
            public string EmissiveMapPath { get; set; }
            public ImageC? NormalMap { get; set; }
            public ImageC? HeightMap { get; set; }
            public ImageC? SpecularMap { get; set; }
            public ImageC? AmbientOcclusionMap { get; set; }
            public ImageC? RoughnessMap { get; set; }
            public ImageC? EmissiveMap { get; set; }
        }

        private List<TombEngineAtlas> CreateAtlas(IReadOnlyList<ParentTextureArea> textures, int numPages, bool forceMinimumPadding, VectorInt2 atlasSize, bool uvrotate)
        {
            var sidecarLoadingCache = new Dictionary<Texture, SidecarLoadingCacheEntry>();

            var atlasList = new List<TombEngineAtlas>();
            for (int i = 0; i < numPages; i++)
            {
                atlasList.Add(new TombEngineAtlas { ColorMap = ImageC.CreateNew(atlasSize.X, atlasSize.Y) });
            }

            var actualPadding = 0;
            if (!uvrotate)
            {
                actualPadding = (_padding == 0 && forceMinimumPadding) ? _minimumPadding : _padding;
            }

            void EnsureMap(ref ImageC? image, ColorC value)
            {
                if (image is null)
                {
                    image = ImageC.CreateNew(atlasSize.X, atlasSize.Y);
                    image.Value.Fill(value);
                }
            }

            int x, y;

            for (int i = 0; i < textures.Count; i++)
            {
                var p = textures[i];

                if (p.Texture == null || p.Texture.Image == null)
                {
                    _progressReporter.ReportWarn("Texture null: " + i);
                    continue;
                }

                x = (int)p.Area.Start.X;
                y = (int)p.Area.Start.Y;
                var width = (int)p.Area.Width;
                var height = (int)p.Area.Height;

                var image = atlasList[p.Page];

                var destX = p.PicturePosition.X;
                var destY = p.PicturePosition.Y;

                // Always copy color data
                image.ColorMap.CopyFrom(destX, destY, p.Texture.Image, x, y, width, height);
                AddPadding(p, p.Texture.Image, image.ColorMap, actualPadding);

                // Try sidecar loading
                if (!sidecarLoadingCache.ContainsKey(p.Texture))
                {
                    var textureAbsolutePath = string.Empty;

                    if (p.Texture is LevelTexture)
                        textureAbsolutePath = p.Texture.Image.FileName;
                    else if (p.Texture is ImportedGeometryTexture)
                        textureAbsolutePath = ((ImportedGeometryTexture)p.Texture).AbsolutePath;
                    else if (p.Texture is WadTexture)
                        textureAbsolutePath = ((WadTexture)p.Texture).AbsolutePath;

                    var cacheEntry = new SidecarLoadingCacheEntry();
					var materialData = MaterialData.TryLoadForTexture(p.Texture, textureAbsolutePath);

                    void TryLoadMap(string mapName, bool isFound, Func<MaterialData, string> pathSelector, Action<ImageC> assignImage, Action<string> assignPath)
                    {
                        var mapPath = pathSelector(materialData);
                        if (string.IsNullOrEmpty(mapPath))
                            return;

                        if (!isFound)
                        {
                            _progressReporter.ReportWarn($"{mapName} not found: {mapPath}");
                            return;
                        }

                        try
                        {
                            var potentialImage = ImageC.FromFile(mapPath);
                            if (potentialImage.Size == p.Texture.Image.Size)
                            {
                                assignImage(potentialImage);
                                assignPath(mapPath);
                                logger.Info($"{mapName} found: {mapPath}");
                            }
                            else
                            {
                                _progressReporter.ReportWarn(
                                    $"Texture file '{p.Texture}' has a {mapName.ToLower()} with a different size and was ignored.");
                            }
                        }
                        catch (Exception)
                        {
                            _progressReporter.ReportWarn($"Error while loading {mapName.ToLower()}: {mapPath}");
                        }
                    }

                    if (!string.IsNullOrEmpty(textureAbsolutePath))
                    {
                        cacheEntry.MaterialType = materialData.Type;

                        TryLoadMap("Normal map", materialData.IsNormalMapFound, m => m.NormalMap,
                            img => cacheEntry.NormalMap = img, path => cacheEntry.NormalMapPath = path );

                        // LEGACY: for legacy compatibility, try to load external bump map textures or generate automatically,
                        // if no normal was provided with sidecar loading, and fill the cache.
                        if (cacheEntry.NormalMap is null && p.Texture is LevelTexture tex)
                        {
                            string bumpPath = _level.Settings.MakeAbsolute(tex.BumpPath);

                            TryLoadMap("Custom bump map", File.Exists(bumpPath), _ => bumpPath,
                                img => cacheEntry.NormalMap = img, path => cacheEntry.NormalMapPath = path);

                            // If also no custom bump path was found, we'll automatically generate the normal map later
                        }

                        TryLoadMap("Height map", materialData.IsHeightMapFound, m => m.HeightMap,
                            img => cacheEntry.HeightMap = img, path => cacheEntry.HeightMapPath = path);

                        // TODO: Copy R channel of height map to A channel. Must be later done in CopySingleChannelFrom.
                        if (cacheEntry.HeightMap is not null)
                        {
                            var heightMap = cacheEntry.HeightMap.Value;
                            Parallel.For(0, heightMap.Height, yy =>
                            {
                                for (int xx = 0; xx < heightMap.Width; xx++)
                                {
                                    var heightPixel = heightMap.GetPixel(xx, yy);
                                    heightPixel.A = heightPixel.R;
                                    heightMap.SetPixel(xx, yy, heightPixel);
                                }
                            });
                        }

                        TryLoadMap("Specular map", materialData.IsSpecularMapFound, m => m.SpecularMap,
                            img => cacheEntry.SpecularMap = img, path => cacheEntry.SpecularMapPath = path);

                        TryLoadMap("Ambient occlusion map", materialData.IsAmbientOcclusionMapFound, m => m.AmbientOcclusionMap,
                            img => cacheEntry.AmbientOcclusionMap = img, path => cacheEntry.AmbientOcclusionMapPath = path);

                        TryLoadMap("Roughness map", materialData.IsRoughnessMapFound,  m => m.RoughnessMap,
                            img => cacheEntry.RoughnessMap = img, path => cacheEntry.RoughnessMapPath = path);

                        TryLoadMap("Emissive map", materialData.IsEmissiveMapFound, m => m.EmissiveMap,
                            img => cacheEntry.EmissiveMap = img, path => cacheEntry.EmissiveMapPath = path);
                    }

                    sidecarLoadingCache.Add(p.Texture, cacheEntry);
                }

                var currentCacheEntry = sidecarLoadingCache[p.Texture];

                // Normal map processing
                if (currentCacheEntry.NormalMap is not null)
                {
                    EnsureMap(ref image.NormalMap, new ColorC(128, 128, 255));
                    image.NormalMap.Value.CopyFrom(destX, destY, currentCacheEntry.NormalMap.Value, x, y, width, height);
                }
                else if (p.Texture is LevelTexture)
                {
                    // LEGACY: generate normal maps programmatically if no sidecar normal or bump map was provided
                    // and bump mapping is requested for this texture

                    var tex = p.Texture as LevelTexture;

                    // Only for level textures, try to generate normal maps
                    var level = tex.GetBumpMappingLevelFromTexCoord(p.Area.GetMid());

                    var bumpImage = ImageC.CreateNew(width, height);
                    bumpImage.CopyFrom(0, 0, p.Texture.Image, x, y, width, height);

                    float sobelLevel = 0;
                    float sobelStrength = 0;

                    switch (level)
                    {
                        case BumpMappingLevel.Level1:
                            sobelLevel = 0.004f;
                            sobelStrength = 0.003f;
                            break;
                        case BumpMappingLevel.Level2:
                            sobelLevel = 0.007f;
                            sobelStrength = 0.004f;
                            break;
                        case BumpMappingLevel.Level3:
                            sobelLevel = 0.009f;
                            sobelStrength = 0.008f;
                            break;
                    }

                    // Init the normal map if not done yet
                    EnsureMap(ref image.NormalMap, new ColorC(128, 128, 255));

                    if (level != BumpMappingLevel.None)
                    {
                        // Normal maps are derived with a grayscale Sobel filter.
                        bumpImage = ImageC.GrayScaleFilter(bumpImage, true, 0, 0, bumpImage.Width, bumpImage.Height);
                        bumpImage = ImageC.SobelFilter(bumpImage, sobelStrength, sobelLevel, SobelFilterType.Sobel, 0, 0, bumpImage.Width, bumpImage.Height);
                    }
                    else
                        // Neutral Bump
                        bumpImage.Fill(new ColorC(128, 128, 255));

                    image.NormalMap.Value.CopyFrom(destX, destY, bumpImage, 0, 0, width, height);
                }

                // Add padding for normal map
                if (image.NormalMap is not null)
                    AddPadding(p, image.NormalMap.Value, image.NormalMap.Value, actualPadding, destX, destY);

                // Ambient occlusion map
                if (currentCacheEntry.AmbientOcclusionMap is not null)
                {
                    EnsureMap(ref image.ORSHMap, new ColorC(255, 255, 0));
                    image.ORSHMap.Value.CopySingleChannelFrom(destX, destY, currentCacheEntry.AmbientOcclusionMap.Value, x, y, width, height, ImageChannel.R);
                }

                // Roughness map
                if (currentCacheEntry.RoughnessMap is not null)
                {
                    EnsureMap(ref image.ORSHMap, new ColorC(255, 255, 0));
                    image.ORSHMap.Value.CopySingleChannelFrom(destX, destY, currentCacheEntry.RoughnessMap.Value, x, y, width, height, ImageChannel.G);
                }

                // Specular map
                if (currentCacheEntry.SpecularMap is not null)
                {
                    EnsureMap(ref image.ORSHMap, new ColorC(255, 255, 0));
                    image.ORSHMap.Value.CopySingleChannelFrom(destX, destY, currentCacheEntry.SpecularMap.Value, x, y, width, height, ImageChannel.B);
                }
                else
                {
                    // In this case, for reflective materials, let's create a dummy white specular map on the fly
						if (MaterialCatalog.IsReflectiveType(currentCacheEntry.MaterialType))
                    {
                        var dummySpecularMap = ImageC.CreateNew(width, height);
                        dummySpecularMap.Fill(new ColorC(128, 128, 128));

                        EnsureMap(ref image.ORSHMap, new ColorC(255, 255, 0));
                        image.ORSHMap.Value.CopySingleChannelFrom(destX, destY, dummySpecularMap, 0, 0, width, height, ImageChannel.B);
                    }
                }

                // Height map
                if (currentCacheEntry.HeightMap is not null)
                {
                    EnsureMap(ref image.ORSHMap, new ColorC(255, 255, 0));
                    image.ORSHMap.Value.CopySingleChannelFrom(destX, destY, currentCacheEntry.HeightMap.Value, x, y, width, height, ImageChannel.A);
                }

                // Add padding here for AmbientOcclusionRoughnessSpecularMap because we have packed three textures in RGB channels
                if (image.ORSHMap is not null)
                    AddPadding(p, image.ORSHMap.Value, image.ORSHMap.Value, actualPadding, destX, destY);

                // Emissive map
                if (currentCacheEntry.EmissiveMap is not null)
                {
                    EnsureMap(ref image.EmissiveMap, new ColorC(0, 0, 0, 255));
                    image.EmissiveMap.Value.CopyFrom(destX, destY, currentCacheEntry.EmissiveMap.Value, x, y, width, height);
                    AddPadding(p, image.EmissiveMap.Value, image.EmissiveMap.Value, actualPadding, destX, destY);
                }
            }

            for (int i = 0; i < textures.Count; i++)
            {
            }

            return atlasList;
        }

        // Expands edge pixels to create padding which prevents border bleeding problems.

        private static void AddPadding(ParentTextureArea texture, ImageC from, ImageC to, int padding, int? customX = null, int? customY = null)
        {
            EdgePadding.Extend(from, customX ?? (int)texture.Area.Start.X, customY ?? (int)texture.Area.Start.Y, (int)texture.Area.Width, (int)texture.Area.Height,
                to, texture.PositionInPage, texture.Padding, padding);
        }

        // Groups all textures by their attributes, cleans them up and builds actual texture data.

        public void LayOutAllData()
        {
            if (_dataHasBeenLaidOut) return;
            _dataHasBeenLaidOut = true;

            // Before any other action, lay out animated textures
            PrepareAnimatedTextures();

            // Subdivide textures in 3 blocks: room, objects, bump
            var roomTextures = _parentRoomTextureAreas.Parents;
            var moveablesTextures = _parentMoveableTextureAreas.Parents;
            var staticsTextures = _parentStaticTextureAreas.Parents;

            // Cleanup duplicated parent areas.
            if (!_level.Settings.FastMode)
            {
                roomTextures = EqualPictures.Unite(roomTextures);
                moveablesTextures = EqualPictures.Unite(moveablesTextures);
                staticsTextures = EqualPictures.Unite(staticsTextures);

                // The texture infos of equal frames use the place of the first one, but the others stay on the atlas too.
                foreach (var animation in _actualAnimTextures)
                    EqualPictures.Unite(animation.CompiledAnimation.Parents);
            }

            // Sort textures by their TopmostAndUnpadded property (waterfalls first!)
            roomTextures = roomTextures
                .OrderBy(item => item.SortingBlendMode)
                .ThenByDescending(item => item.Area.Size.X * item.Area.Size.Y)
                .ToList();

            moveablesTextures = moveablesTextures
               .OrderBy(item => item.SortingBlendMode)
               .ThenByDescending(item => item.Area.Size.X * item.Area.Size.Y)
               .ToList();

            staticsTextures = staticsTextures
               .OrderBy(item => item.SortingBlendMode)
               .ThenByDescending(item => item.Area.Size.X * item.Area.Size.Y)
               .ToList();

            // Calculate new X, Y of each texture area
            int numRoomsAtlases = PlaceTexturesInMap(roomTextures);
            int numMoveablesAtlases = PlaceTexturesInMap(moveablesTextures);
            int numStaticsAtlases = PlaceTexturesInMap(staticsTextures);

            var animatedAtlasSizes = new List<VectorInt2>();
            for (int n = 0; n < _actualAnimTextures.Count; n++)
            {
                animatedAtlasSizes.Add(PlaceAnimatedTexturesInMap(_actualAnimTextures[n].CompiledAnimation.Parents, _actualAnimTextures[n].Origin.AnimationType == AnimatedTextureAnimationType.UVRotate));
            }

            // In TombEngine, we pack textures in 4K pages and we can use big textures up to 256 pixels without bleeding
            VectorInt2 atlasSize = new VectorInt2(MaxTileSize, MaxTileSize);

            RoomsAtlas = CreateAtlas(roomTextures, numRoomsAtlases, true, atlasSize, false);
            MoveablesAtlas = CreateAtlas(moveablesTextures, numMoveablesAtlases, true, atlasSize, false);
            StaticsAtlas = CreateAtlas(staticsTextures, numStaticsAtlases, true, atlasSize, false);

            AnimatedAtlas = new List<TombEngineAtlas>();
            for (int n = 0; n < _actualAnimTextures.Count; n++)
            {
                AnimatedAtlas.AddRange(CreateAtlas(_actualAnimTextures[n].CompiledAnimation.Parents, 1, false,
                    animatedAtlasSizes[n],
                    _actualAnimTextures[n].Origin.AnimationType == AnimatedTextureAnimationType.UVRotate));
            }

#if DEBUG
            try
            {
                Directory.CreateDirectory("OutputDebug");

                for (int n = 0; n < RoomsAtlas.Count; n++)
                {
                    RoomsAtlas[n].ColorMap.SaveToFile("OutputDebug\\RoomsAtlas" + n + ".png");
                    RoomsAtlas[n].NormalMap?.SaveToFile("OutputDebug\\RoomsAtlas" + n + "_N.png");
                    RoomsAtlas[n].ORSHMap?.SaveToFile("OutputDebug\\RoomsAtlas" + n + "_AOS.png");
                    RoomsAtlas[n].EmissiveMap?.SaveToFile("OutputDebug\\RoomsAtlas" + n + "_E.png");
                }

                for (int n = 0; n < MoveablesAtlas.Count; n++)
                {
                    MoveablesAtlas[n].ColorMap.SaveToFile("OutputDebug\\MoveablesAtlas" + n + ".png");
                    MoveablesAtlas[n].NormalMap?.SaveToFile("OutputDebug\\MoveablesAtlas" + n + "_N.png");
                    MoveablesAtlas[n].ORSHMap?.SaveToFile("OutputDebug\\MoveablesAtlas" + n + "_AOS.png");
                    MoveablesAtlas[n].EmissiveMap?.SaveToFile("OutputDebug\\MoveablesAtlas" + n + "_E.png");
                }

                for (int n = 0; n < StaticsAtlas.Count; n++)
                {
                    StaticsAtlas[n].ColorMap.SaveToFile("OutputDebug\\StaticsAtlas" + n + ".png");
                    StaticsAtlas[n].NormalMap?.SaveToFile("OutputDebug\\StaticsAtlas" + n + "_N.png");
                    StaticsAtlas[n].ORSHMap?.SaveToFile("OutputDebug\\StaticsAtlas" + n + "_AOS.png");
                    StaticsAtlas[n].EmissiveMap?.SaveToFile("OutputDebug\\StaticsAtlas" + n + "_E.png");
                }

                for (int n = 0; n < AnimatedAtlas.Count; n++)
                {
                    AnimatedAtlas[n].ColorMap.SaveToFile("OutputDebug\\AnimatedAtlas" + n + ".png");
                    AnimatedAtlas[n].NormalMap?.SaveToFile("OutputDebug\\AnimatedAtlas" + n + "_N.png");
                    AnimatedAtlas[n].ORSHMap?.SaveToFile("OutputDebug\\AnimatedAtlas" + n + "_AOS.png");
                    AnimatedAtlas[n].EmissiveMap?.SaveToFile("OutputDebug\\AnimatedAtlas" + n + "_E.png");
                }
            }
            catch { }   
#endif

            // Finally compile all texinfos
            BuildTextureInfos(animatedAtlasSizes);
        }

		private void BuildTextureInfos(IReadOnlyList<VectorInt2> animatedAtlasSizes)
		{
			float maxSize = (float)MaxTileSize - (1.0f / (float)(MaxTileSize - 1));

			bool hasAlphaBlending = _level.Settings.Engine.Textures.HasAlphaBlending;

			_objectTextures = new SortedDictionary<int, ObjectTexture>();

			// Helper local function for repetitive pattern
			void ProcessAreas(IReadOnlyList<ParentTextureArea> parents)
			{
				TextureAlpha.Resolve(parents, hasAlphaBlending);
				foreach (var parent in parents)
				{
					foreach (var child in parent.Children)
					{
						if (_objectTextures.ContainsKey(child.TexInfoIndex))
							continue;

						var newObjectTexture = new ObjectTexture(parent, child, parent.Page, new VectorInt2(MaxTileSize, MaxTileSize), maxSize);
#if DEBUG
						if (newObjectTexture.TexCoord[0] == newObjectTexture.TexCoord[1] ||
							newObjectTexture.TexCoord[0] == newObjectTexture.TexCoord[2] ||
							newObjectTexture.TexCoord[1] == newObjectTexture.TexCoord[2] ||
							newObjectTexture.TexCoord[0].X < 0 || newObjectTexture.TexCoord[0].Y < 0 ||
							newObjectTexture.TexCoord[1].X < 0 || newObjectTexture.TexCoord[1].Y < 0 ||
							newObjectTexture.TexCoord[2].X < 0 || newObjectTexture.TexCoord[2].Y < 0 ||
							(!child.IsForTriangle && newObjectTexture.TexCoord[0] == newObjectTexture.TexCoord[3]) ||
							(!child.IsForTriangle && newObjectTexture.TexCoord[1] == newObjectTexture.TexCoord[3]) ||
							(!child.IsForTriangle && newObjectTexture.TexCoord[2] == newObjectTexture.TexCoord[3]) ||
							(!child.IsForTriangle && (newObjectTexture.TexCoord[3].X < 0 || newObjectTexture.TexCoord[3].Y < 0)))
						{
							_progressReporter.ReportWarn(
								"Compiled TexInfo " + child.TexInfoIndex + " is broken, coordinates are invalid.");
						}
#endif
						_objectTextures.Add(child.TexInfoIndex, newObjectTexture);
					}
				}
			}

			// Process texture sets
			ProcessAreas(_parentRoomTextureAreas.Parents);
			ProcessAreas(_parentMoveableTextureAreas.Parents);
			ProcessAreas(_parentStaticTextureAreas.Parents);

			// Process animated textures
			for (int n = 0; n < _actualAnimTextures.Count; n++)
			{
				var parents = _actualAnimTextures[n].CompiledAnimation.Parents;

				TextureAlpha.Resolve(parents, hasAlphaBlending);
				foreach (var parent in parents)
				{
					foreach (var child in parent.Children)
					{
						if (!_objectTextures.ContainsKey(child.TexInfoIndex))
							_objectTextures.Add(child.TexInfoIndex, new ObjectTexture(parent, child, n, animatedAtlasSizes[n], maxSize));
					}
				}
			}
		}

		// Sorts animated textures and prepares index table to layout them later.
		// We need to build index table in advance of CleanUp() call, because after that step animated texture order
		// gets shuffled.

		private void PrepareAnimatedTextures()
        {
            // Put UVRotate sequences first
            _actualAnimTextures = _actualAnimTextures.OrderBy(item => !item.Origin.IsUvRotate).ToList();

            // Build index table
            _animTextureIndices = new List<List<int>>();
            foreach (var compiledAnimatedTexture in _actualAnimTextures)
            {
                var list = new List<int>();
                var orderedFrameList = compiledAnimatedTexture.CompiledAnimation.Parents.SelectMany(x => x.Children).OrderBy(c => c.TexInfoIndex).ToList();
                foreach (var frame in orderedFrameList)
                    list.Add(frame.TexInfoIndex);

                _animTextureIndices.Add(list);
            }
        }

        public void WriteAnimatedTextures(BinaryWriterEx writer)
        {
            writer.Write((int)_actualAnimTextures.Count);
            for (int i = 0; i < _actualAnimTextures.Count; i++)
            {
                byte animType = 0;

                switch (_actualAnimTextures[i].Origin.AnimationType)
                {
                    default:
                    case AnimatedTextureAnimationType.Frames:
                        animType = 0;
                        break;

                    case AnimatedTextureAnimationType.UVRotate:
                        animType = 1;
                        break;

                    case AnimatedTextureAnimationType.Video:
                        animType = 2;
                        break;
                }

                writer.Write(i);
                writer.Write((byte)_actualAnimTextures[i].Origin.Fps);
                writer.Write((byte)animType);
                writer.Write((float)(animType == 1 ? _actualAnimTextures[i].Origin.TenUvRotateDirection : 0));
                writer.Write((float)(animType == 1 ? _actualAnimTextures[i].Origin.TenUvRotateSpeed : 0.0f));
                writer.Write(_animTextureIndices[i].Count); // Number of frames

                foreach (var frame in _animTextureIndices[i])
                {
                    var texture = _objectTextures[(int)frame];

                    // Coordinates of each frame
                    writer.Write(texture.TexCoordFloat[0].X);
                    writer.Write(texture.TexCoordFloat[0].Y);
                    writer.Write(texture.TexCoordFloat[1].X);
                    writer.Write(texture.TexCoordFloat[1].Y);
                    writer.Write(texture.TexCoordFloat[2].X);
                    writer.Write(texture.TexCoordFloat[2].Y);
                    writer.Write(texture.TexCoordFloat[3].X);
                    writer.Write(texture.TexCoordFloat[3].Y);
                }
            }
        }

        public List<ObjectTexture> GetObjectTextures()
        {
            return _objectTextures.Values.ToList();
        }

        public Tuple<int, int> GetAnimatedTexture(int tid)
        {
            for (int i = 0; i < _animTextureIndices.Count; i++)
                for (int j = 0; j < _animTextureIndices[i].Count; j++)
                    if (_animTextureIndices[i][j] == tid)
                        return new Tuple<int, int>(i, j);
            return null;
        }

    }
}