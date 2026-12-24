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

        // Numbers the texture infos.

        private readonly TexInfoCounter _counter = new();

        // Finds the animation that a face shows. Only the animations that faces show go into the level.

        private readonly TextureAnimations _animations;

        // Those animations in the order of the level file.

        private List<TextureAnimation> _shownAnimations = [];

        // UVRotate count should be placed after anim texture data to identify how many first anim seqs
        // should be processed using UVRotate engine function

        public int UvRotateCount => _animatedSequences.Count(seq => seq.Origin.IsUvRotate);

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

        public int TexturesCount => _counter.Count;

        // Final texture pages 
        public List<TombEngineAtlas> RoomsAtlas { get; private set; }
        public List<TombEngineAtlas> MoveablesAtlas { get; private set; }
        public List<TombEngineAtlas> StaticsAtlas { get; private set; }
        public List<TombEngineAtlas> AnimatedAtlas { get; private set; }


        // Precompiled object textures are kept in this dictionary.
        private SortedDictionary<int, ObjectTexture> _objectTextures;

        // Precompiled anim texture indices are kept separately to avoid
        // messing up after texture page cleanup.
        private List<AnimatedSequence> _animatedSequences = [];

        // Expose the latter publicly, because TRNG compiler needs it
        public ReadOnlyCollection<KeyValuePair<AnimatedTextureSet, ReadOnlyCollection<int>>> AnimatedTextures
        {
            get
            {
                var result = new List<KeyValuePair<AnimatedTextureSet, ReadOnlyCollection<int>>>();
                foreach (var sequence in _animatedSequences)
                    result.Add(new KeyValuePair<AnimatedTextureSet, ReadOnlyCollection<int>>
                        (sequence.Origin, sequence.Frames.Select(frame => frame.TexInfoIndex).ToList().AsReadOnly()));
                return result.AsReadOnly();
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

            _animations = new TextureAnimations(TexInfoLookupRules.TombEngine, MaxTileSize, _level.Settings.AnimatedTextureSets, _counter);
            _animations.Prepare(_level.Settings.AnimatedTextureSets, TextureDestination.RoomOrAggressive);

            foreach (var wad in _level.Settings.Wads)
            {
                var usedMoveablesTextures = wad.Wad.Moveables
                    .SelectMany(m => m.Value.Meshes)
                    .SelectMany(msh => msh.Polys)
                    .Select(p => p.Texture.Texture)
                    .Distinct()
                    .ToList();

                _animations.Prepare(wad.Wad.AnimatedTextureSets
                    .Where(s => s.Frames.Any(f => usedMoveablesTextures.Contains(f.Texture))), TextureDestination.Moveable);

                var usedStaticsTextures = wad.Wad.Statics
                   .Select(m => m.Value.Mesh)
                   .SelectMany(m => m.Polys)
                   .Select(p => p.Texture.Texture)
                   .Distinct()
                   .ToList();

                _animations.Prepare(wad.Wad.AnimatedTextureSets
                    .Where(s => s.Frames.Any(f => usedStaticsTextures.Contains(f.Texture))), TextureDestination.Static);
            }

        }

        // Gets the texture info for what a face asks for.

        public FaceTexture AddTexture(TextureRequest request)
        {
            if (_dataHasBeenLaidOut)
                throw new InvalidOperationException("Data has been already laid out for this TexInfoManager. Reinitialize it if you want to restart texture collection.");

            return _animations.Find(request) ?? AddOrdinaryTexture(request);
        }

        // Gets the texture info of an area that belongs to no animation, a new one when no face showed the area before.

        private FaceTexture AddOrdinaryTexture(TextureRequest request)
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
                match.Child.TexInfoIndex = _counter.Take();
            }

            match.Parent.Use(request);
            return new FaceTexture(match.Child.TexInfoIndex, match.Rotation);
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
                foreach (var animation in _shownAnimations)
                    EqualPictures.Unite(animation.Areas.Parents);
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
            for (int n = 0; n < _shownAnimations.Count; n++)
            {
                animatedAtlasSizes.Add(PlaceAnimatedTexturesInMap(_shownAnimations[n].Areas.Parents, _shownAnimations[n].Origin.AnimationType == AnimatedTextureAnimationType.UVRotate));
            }

            // In TombEngine, we pack textures in 4K pages and we can use big textures up to 256 pixels without bleeding
            VectorInt2 atlasSize = new VectorInt2(MaxTileSize, MaxTileSize);

            RoomsAtlas = CreateAtlas(roomTextures, numRoomsAtlases, true, atlasSize, false);
            MoveablesAtlas = CreateAtlas(moveablesTextures, numMoveablesAtlases, true, atlasSize, false);
            StaticsAtlas = CreateAtlas(staticsTextures, numStaticsAtlases, true, atlasSize, false);

            AnimatedAtlas = new List<TombEngineAtlas>();
            for (int n = 0; n < _shownAnimations.Count; n++)
            {
                AnimatedAtlas.AddRange(CreateAtlas(_shownAnimations[n].Areas.Parents, 1, false,
                    animatedAtlasSizes[n],
                    _shownAnimations[n].Origin.AnimationType == AnimatedTextureAnimationType.UVRotate));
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
			for (int n = 0; n < _shownAnimations.Count; n++)
			{
				var parents = _shownAnimations[n].Areas.Parents;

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
            _shownAnimations = _animations.Shown.OrderBy(item => !item.Origin.IsUvRotate).ToList();

            _animatedSequences = _shownAnimations.Select(item => item.ToSequence()).ToList();
        }

        public void WriteAnimatedTextures(BinaryWriterEx writer)
        {
            writer.Write((int)_animatedSequences.Count);
            for (int i = 0; i < _animatedSequences.Count; i++)
            {
                byte animType = 0;

                switch (_animatedSequences[i].Origin.AnimationType)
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
                writer.Write((byte)_animatedSequences[i].Origin.Fps);
                writer.Write((byte)animType);
                writer.Write((float)(animType == 1 ? _animatedSequences[i].Origin.TenUvRotateDirection : 0));
                writer.Write((float)(animType == 1 ? _animatedSequences[i].Origin.TenUvRotateSpeed : 0.0f));
                writer.Write(_animatedSequences[i].Frames.Count); // Number of frames

                foreach (var frame in _animatedSequences[i].Frames)
                {
                    var texture = _objectTextures[frame.TexInfoIndex];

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
            for (int i = 0; i < _animatedSequences.Count; i++)
                for (int j = 0; j < _animatedSequences[i].Frames.Count; j++)
                    if (_animatedSequences[i].Frames[j].TexInfoIndex == tid)
                        return new Tuple<int, int>(i, j);
            return null;
        }

    }
}